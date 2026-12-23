// STO-06. CaseCheck의 모의 인증 스키마와 메모리 DB만 사용한다.
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { PGlite } = require('@electric-sql/pglite')

async function main() {
    const root = path.resolve(__dirname, '../..')
    const db = new PGlite()
    const run = file => db.exec(fs.readFileSync(path.join(root, file), 'utf8').replaceAll('\r', ''))
    const counts = async () => (await db.query(`select
        (select count(*) from auth.users) users,
        (select count(*) from auth.sessions) sessions,
        (select count(*) from public.game_runs) runs,
        (select count(*) from public.game_saves) saves,
        (select count(*) from public.save_backups) backups,
        (select count(*) from public.processed_requests) requests`)).rows
    try {
        await run('Tools/CaseCheck/auth.sql')
        const dir = 'supabase/migrations/'
        const files = fs.readdirSync(path.join(root, dir)).filter(f => f.endsWith('.sql')).sort()
        for (const file of files) await run(dir + file)
        const before = await counts()
        await assert.rejects(run('docs/features/storage/verify-move.sql'), {
            code: 'P0001', message: 'STORAGE_MOVE_OK'
        })
        assert.deepEqual(await counts(), before)
        console.log('STORAGE_MOVE_OK', files.length, 'migrations, rollback OK')
    } finally {
        await db.close()
    }
}

main().catch(error => {
    console.error(error.message, error.where)
    process.exitCode = 1
})
