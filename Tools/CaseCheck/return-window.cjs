// 최초 파괴 뒤 책갈피 확정 시각이 KPI 25의 30초 경계에 미치는 영향만 본다.
const {sql}=require('../KpiCheck/check.cjs')
module.exports=async({run,exec,rows,one,save,request,periodic,id,assert,bookmarks})=>{
    await run('first destruction and bookmark at 30s/31s',async()=>{
        const g=await save()
        const equipment_id=g.equipment_state.instance_id
        await exec(`update analytics_preferences set selected_at=now()-interval '2 minutes';
            update game_runs set started_at=now()-interval '60 seconds';
            update game_events set occurred_at=now()-interval '60 seconds';
            update processed_requests set processed_at=now()-interval '60 seconds';
            update player_progress set tutorial_state='{"completed":["T01"]}';
            update game_saves set current_level=99,highest_level=99,current_gold=100000,
                play_state=play_state||jsonb_build_object('paused_equipment_id',equipment_state->'instance_id'),
                equipment_state=equipment_state||'{"current_level":99,"highest_level":99,"equipment_id":"EQ-020"}'`)
        const seed=await one(`select n from generate_series(1,1000) n
            where (select random() from setseed(n/1000.0)) between 0.96 and 0.99 limit 1`)
        await one('select setseed($1)',[seed/1000])
        const hit=await request('enhance_final',{equipment_id,attempt_id:id(),buff_timer:null})
        assert.equal(hit.result.final_result,'destroy')
        // now()가 고정된 단일 거래다. 중단 추정의 입력만 배치하고 추정 이벤트와 보고서는 그대로 읽는다.
        await rows("update processed_requests set processed_at=now()-interval '40 seconds' where request_id=$1",[hit.request_id])
        for(const t of ['destruction_logs','enhancement_logs','game_events','currency_logs']){
            await exec("update "+t+" set occurred_at=now()-interval '40 seconds' where occurred_at=now()")
        }
        const key=id()
        await periodic(g.run_id,{codex:{seen:[],last_category:'equipment',cover_seen:true}},key)
        const period=await one("select jsonb_build_array(now()-interval '1 hour',now(),now())")
        for(const seconds of [30,31]){
            await exec('savepoint bookmark_time')
            await rows(`update processed_requests set processed_at=now()-interval '40 seconds'+$2*interval '1 second'
                where request_id=$1`,[key,seconds])
            await request('load_game',{mode:'check',execution_id:id()},{load:true})
            const gap=await one(`select extract(epoch from e.occurred_at-d.occurred_at)::int
                from game_events e join destruction_logs d using(run_id) where e.event_type='run_interrupted'`)
            assert.equal(gap,bookmarks?seconds:0)
            const result=await rows(sql('25-return.sql'),period)
            assert.equal(result.length,1)
            const {estimated30,stopped30,base30,pending30}=result[0]
            assert.deepEqual([estimated30,stopped30,base30,pending30],gap<=30?[1,0,0,0]:[0,0,1,0])
            console.log('bookmark',seconds,'gap',gap,{estimated30,stopped30,base30,pending30})
            await exec('rollback to bookmark_time; release bookmark_time')
        }
    })
}
