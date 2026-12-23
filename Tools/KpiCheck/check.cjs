const fs = require('node:fs')
const path = require('node:path')
const assert = require('node:assert/strict')
const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const sqlDir = 'docs/qa/sql/'
const reports = fs.readdirSync(path.join(root, sqlDir)).filter(f => /^\d+-.+\.sql$/.test(f))

function sql(file) {
    assert(reports.includes(file), reports.join(', '))
    const parts = ['sample.sql']
    if (['24-ending.sql','25-return.sql'].includes(file)) parts.push('period.sql')
    if (file.startsWith('26-') || file === '27-stability.sql') parts.push('requests.sql')
    return [...parts, file].map(name => read(sqlDir + name)).join('\n')
}

async function check() {
    const start = performance.now()
    const { PGlite } = require('@electric-sql/pglite')
    const db = new PGlite()
    try {
        await db.exec(`
            create role anon;
            create role authenticated;
            create schema auth;
            create table auth.users(id uuid primary key, email text, raw_user_meta_data jsonb);
            create table auth.sessions(id uuid primary key, user_id uuid, created_at timestamptz);
            create function auth.uid() returns uuid language sql as 'select null::uuid';
            create function auth.jwt() returns jsonb language sql as 'select null::jsonb';
        `)
        const migrations = 'supabase/migrations/'
        const files = fs.readdirSync(path.join(root, migrations)).filter(f => f.endsWith('.sql')).sort()
        for (const file of files) {
            await db.exec(read(migrations + file)).catch(e => { throw Error(file + ': ' + e.message) })
        }
        console.log(files.length, 'migrations')
        // 가짜 회차를 만들기 전에 모든 보고서를 읽기 전용으로도 실행한다.
        await db.exec('begin read only')
        for (const file of reports) {
            const statement = sql(file)
            const params = Math.max(0, ...[...statement.matchAll(/\$(\d+)/g)].map(m => Number(m[1])))
            const { rows } = await db.query(statement, Array(params).fill(null))
            if (file === '21-samples.sql') assert.equal(Number(rows[0].events), 0)
            else assert.equal(rows.length, 0, file)
        }
        await db.exec('rollback')
        console.log(reports.length, 'read-only reports OK')
        await db.exec(read('Tools/KpiCheck/fixtures.sql'))
        const tested = new Set()
        async function query(file, params = []) {
            tested.add(file)
            return (await db.query(sql(file), params)).rows
        }
        for (const suite of fs.readdirSync(__dirname).filter(f => f.endsWith('.test.cjs')).sort()) {
            await db.exec('begin')
            await require('./' + suite)({ assert, query, db })
            await db.exec('rollback')
            console.log(suite, 'OK')
        }
        assert.deepEqual([...tested].sort(), reports.sort())
    } finally {
        await db.close()
    }
    const ms = performance.now() - start
    console.log(Math.round(ms), 'ms')
    assert(ms < 60000)
}

if (require.main !== module) module.exports = { sql, read, reports }
else if (process.argv[2] === '--sql') console.log(sql(process.argv[3]))
else check().catch(e => {
    console.error(e.stack, e.detail ?? '', e.position ?? '')
    process.exitCode = 1
})
