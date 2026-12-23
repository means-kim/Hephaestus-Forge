// #376의 후속 판매가 없는 경우. 모의 저장 잔액은 재현용이며 철회 중 거래를 집계에 보충하지 않는다.
const {sql}=require('../KpiCheck/check.cjs')
module.exports=async({run,exec,one,rows,save,request,prepare,id,assert})=>{
    async function check(withdraw){
        const choose=(status,sequence)=>request('update_analytics_participation',
            {status,sequence,notice_version:'2026-12-23'},{load:true})
        await choose('accepted',1)
        await request('start_game',{execution_id:id()},{load:true})
        async function sell(){
            await exec(`update game_saves set current_level=30,highest_level=30,
                equipment_state=equipment_state||'{"current_level":30,"highest_level":30,"equipment_id":"EQ-007"}'`)
            const send=await prepare('sell_equipment',{equipment_id:(await save()).equipment_state.instance_id})
            const response=await send()
            assert.equal(response.result.total_gold,3619)
            return async()=>assert.deepEqual(await send(),response)
        }
        await sell()
        if(withdraw) await choose('declined',2)
        const replay=await sell()
        if(withdraw) await choose('accepted',3)
        const state=await save()
        await replay()
        assert.deepEqual(await save(),state)
        assert.equal(state.current_gold,8238)
        assert.equal(await one('select count(*) from sale_logs'),withdraw?1:2)
        const gaps=await one(`select count(*) from (
            select amount_before,lag(amount_after) over(partition by run_id,currency_type order by event_sequence) as prior
            from currency_logs where event_source='server') changes where amount_before<>prior`)
        assert.equal(gaps,0)
        const [money]=await rows(sql('27-economy.sql'))
        if(withdraw && !money?.runs){
            console.log('excluded withdrawn tail')
            return
        }
        assert.deepEqual([money.runs,+money.gained,+money.spent],[1,withdraw?4619:8238,0])
        if(withdraw) console.log('GAP open economy tail', {gaps,gained:+money.gained,balance:state.current_gold})
    }
    await run('continuous sales',()=>check(false),{start:false})
    await run('last sale while declined',()=>check(true),{start:false})
}
