// 기존 강화 시험의 시나리오 준비·결과 고정 장치를 메모리 DB 안에서만 재사용한다.
module.exports = async ({exec,one,setup,u}) => {
    await setup()
    const source = require('node:fs').readFileSync(require('node:path').resolve(__dirname,'../../docs/features/enhance/verify.sql'),'utf8')
    const from = source.indexOf('create or replace function public._enhance_roll(')
    const to = source.indexOf('v := pg_temp.go',from)
    if(from<0 || to<0) throw Error('verify.sql helper')
    await exec('begin; '+source.slice(from,to))
    const save = async () => one('select to_jsonb(g) from game_saves g')
    const balance = async () => one('select _currency_snapshot(auth.uid())')
    const prep = (lv,initial=0,relics=[],buffs=[],combo=4,gold=1000000) =>
        one('select pg_temp.prep(auth.uid(),$1,$2,$3,$4,$5,$6)',[lv,initial,relics,JSON.stringify(buffs),combo,gold])
    const go = (result,delta=null,final=false,timer=null) =>
        one('select pg_temp.go(auth.uid(),$1,$2,$3,$4)',[result,delta,final,timer])
    const sell = (type='active',ids=null) => one(`select _sell_core(auth.uid(),$1,
        coalesce($2::uuid[],array[(equipment_state->>'instance_id')::uuid])) from game_saves`,[type,ids])
    const target = n => exec('update player_progress set target_enabled=true,target_level='+n)
    async function error(sql) {
        await exec('savepoint probe')
        try { await one(sql); return 'accepted' }
        catch(e) { return e.message }
        finally { await exec('rollback to probe; release probe') }
    }
    return {save,balance,prep,go,sell,target,error}
}
