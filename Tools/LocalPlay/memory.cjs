const {PGlite} = require('@electric-sql/pglite')
const fs = require('node:fs')
const readline = require('node:readline')
const {randomUUID} = require('node:crypto')
const assert = require('node:assert/strict')

const game = new Set([
    'check_recovery', 'enhance_equipment', 'enhance_final', 'finish_run', 'load_game',
    'move_relic', 'move_storage_slot', 'purchase_relic', 'refresh_shop', 'sell_equipment',
    'sell_equipment_batch', 'start_game', 'store_equipment', 'swap_equipment',
    'toggle_shop_lock', 'update_ending_phase', 'update_play_state', 'update_target_level',
    'reset_game_data', 'submit_events', 'update_analytics_participation'
])

async function call(db, name, p) {
    let sql, args
    if (name === 'initialize_player') {
        sql = 'select public.initialize_player($1::uuid)::text as result'
        args = [p.p_request_id]
    } else if (name === 'get_balance_rules') {
        sql = 'select public.get_balance_rules($1::text)::text as result'
        args = [p.p_balance_version_id]
    } else {
        if (!game.has(name)) throw Error('Unsupported local RPC')
        sql = 'select public.' + name + '($1::uuid,$2::uuid,$3::uuid,$4::bigint,$5::jsonb)::text as result'
        args = [p.p_request_id, p.p_run_id, p.p_session_id, p.p_expected_version, JSON.stringify(p.p_payload)]
    }
    return (await db.query(sql, args)).rows[0].result
}

async function smoke(db) {
    await assert.rejects(call(db, 'other', {}), /Unsupported/)
    const player = JSON.parse(await call(db, 'initialize_player', {p_request_id:randomUUID()}))
    assert.equal(player.success, true)
    const execution_id = randomUUID()
    const send = async (name, payload) => {
        const result = JSON.parse(await call(db, name, {p_request_id:randomUUID(), p_run_id:null,
            p_session_id:player.result.session_id, p_expected_version:null, p_payload:payload}))
        assert.equal(result.success, true, result.error_code)
        return result
    }
    await send('load_game', {mode:'check', execution_id})
    await send('start_game', {execution_id})
    const rules = JSON.parse(await call(db, 'get_balance_rules', {p_balance_version_id:'0.1.1'}))
    assert.equal(rules.length, 546)
    await send('load_game', {mode:'resume', execution_id})
    console.log('LOCAL_PLAY_OK')
}

async function run() {
    process.chdir(__dirname)
    const db = new PGlite()
    const exec = file => db.exec(fs.readFileSync(file, 'utf8'))
    const input = readline.createInterface({input:process.stdin, crlfDelay:Infinity})
    const lines = input[Symbol.asyncIterator]()
    try {
        await exec('Tools/CaseCheck/auth.sql')
        for (const f of fs.readdirSync('supabase/migrations').filter(f=>f.endsWith('.sql')).sort())
            await exec('supabase/migrations/' + f)
        await exec('Tools/CaseCheck/player.sql')
        if (process.argv.includes('--smoke')) return await smoke(db)
        for await (const line of lines) {
            try {
                const [name, params] = JSON.parse(line)
                console.log(await call(db, name, params))
            } catch {
                console.log('ERROR')
            }
        }
    } finally {
        input.close()
        await db.close()
    }
}
run().catch(error => {console.error(error.message); process.exitCode = 1})
