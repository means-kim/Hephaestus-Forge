// f99e700d의 공개 관찰값과 비교한다. 실제 Editor의 행이나 요청 시각은 읽지 않는다.
module.exports=async({run,exec,one,save,request,periodic,id,assert})=>{
    await run('decline, first hit, title and resume',async()=>{
        const preference=()=>one('select jsonb_build_array(participation_status,last_sequence) from analytics_preferences')
        assert.deepEqual(await preference(),['pending',0])
        const choice=await request('update_analytics_participation',
            {status:'declined',sequence:1,notice_version:'2026-12-23'},{load:true})
        assert.equal(choice.result.participation_status,'declined')
        assert.deepEqual(await preference(),['declined',1])
        const execution_id=id()
        await request('load_game',{mode:'check',execution_id},{load:true})
        await request('start_game',{execution_id},{load:true})
        const before=await save()
        const equipment_id=before.equipment_state.instance_id
        assert.deepEqual([before.current_level,before.current_gold,before.equipment_state.equipment_id],[0,1000,'EQ-001'])
        const hit=await request('enhance_equipment',{equipment_id,buff_timer:null})
        const after=await save()
        assert.deepEqual([hit.result.level_after,after.current_level,after.current_gold,after.save_version],
            [1,1,1000,before.save_version+1])
        await periodic(after.run_id,{suspend:true})
        await request('load_game',{mode:'check',execution_id},{load:true})
        const title=await save()
        assert.deepEqual([title.run_id,title.current_level,title.current_gold,title.equipment_state.instance_id],
            [after.run_id,1,1000,equipment_id])
        const resumed=await request('load_game',{mode:'resume',execution_id},{load:true})
        const current=await save()
        assert.equal(resumed.state_changes.active_equipment.instance_id,equipment_id)
        assert.deepEqual([current.run_id,current.equipment_state.instance_id,current.current_level,current.current_combo,
            current.current_gold,current.current_ether],[after.run_id,equipment_id,1,1,1000,0])
        assert.equal(await one('select resume_count from game_runs'),1)
        assert.equal(await one("select (_enhance_plan(auth.uid(),true)->>'cost')::int"),11)
        // 복귀 화면의 표시 가격을 별도 거래에서 확인하고 원래 상태로 되돌린다.
        await exec('savepoint price')
        const sale=await request('sell_equipment',{equipment_id})
        assert.equal(sale.result.total_gold,11)
        await exec('rollback to price; release price')
        assert.deepEqual(await save(),current)
        assert.deepEqual(await one(`select jsonb_build_array(s.total_attempts,r.run_statistics->'attempt_count',
            (select count(*) from processed_requests where request_type='enhance_equipment'),
            (select count(*) from processed_requests where request_type='reset_game_data'))
            from game_runs r join player_statistics s using(player_id)`),[1,1,1,0])
        assert.deepEqual(await preference(),['declined',1])
        for(const table of ['game_events','enhancement_logs','sale_logs','currency_logs','destruction_logs',
            'network_logs','error_logs']) assert.equal(await one('select count(*) from '+table),0,table)
    },{start:false})
}
