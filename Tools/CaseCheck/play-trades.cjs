// 격리 Play의 잔액과 두 자루의 이동을 대조한다. 실제 입력별 판정 순서는 알 수 없다.
module.exports=async({one,save,request,assert,equipment_id})=>{
    const shop=()=>one('select public._shop_snapshot(auth.uid())')
    const locks=async()=> (await shop()).slots.map(s=>s.is_locked)
    for(const slot_index of [0,1]){
        const {shop_version,slots}=await shop()
        await request('toggle_shop_lock',{shop_version,slot_index,relic_id:slots[slot_index].relic_id})
        assert.deepEqual(await locks(),[slot_index===0,slot_index===1,false])
    }
    const sale=await request('sell_equipment',{equipment_id})
    assert.equal(sale.result.total_gold,11)
    assert.deepEqual(await locks(),[false,true,false])
    const snapshot=async(level,gold,combo)=>{
        const g=await save()
        assert.deepEqual([g.current_level,g.current_gold,g.current_combo,g.current_ether],[level,gold,combo,0])
        return g.equipment_state.instance_id
    }
    // 기존 강화 시험처럼 시드만 지정하고 비용과 결과는 공개 RPC로 확인한다.
    const hit=async kind=>{
        const rates=await one("select _enhance_plan(auth.uid(),true)#>'{probabilities,final}'")
        const base=rates.great_success+(kind==='failure'?rates.success:0)
        const seed=await one(`select n from generate_series(1,10000) n
            where (select random() from setseed(n/10000.0)) between $1 and $2 limit 1`,
            [base+rates[kind]*.2,base+rates[kind]*.8])
        await one('select setseed($1)',[seed/10000])
        const active=(await save()).equipment_state.instance_id
        const v=await request('enhance_equipment',{equipment_id:active,buff_timer:null})
        assert.equal(v.result.final_result,kind)
    }
    const first=await snapshot(0,1011,0)
    await hit('success')
    assert.equal(await snapshot(1,1001,1),first)
    await request('store_equipment',{slot_index:0,equipment_id:first})
    const second=await snapshot(0,1001,0)
    assert.notEqual(first,second)
    await hit('success')
    assert.equal(await snapshot(1,991,1),second)
    const stored=async()=> (await save()).inventory_state.map(x=>[x.slot_index,x.instance_id,x.current_level])
    assert.deepEqual(await stored(),[[0,first,1]])
    await request('swap_equipment',{slot_index:0,equipment_id:first},{replay:true})
    assert.equal(await snapshot(1,991,0),first)
    assert.deepEqual(await stored(),[[0,second,1]])
    // 거래의 now()는 고정이다. 교체 전 강화 3건은 연타 직전 0.5초 구간 밖에 둔다.
    assert.equal(await one(`with prior as (update processed_requests set processed_at=now()-interval '1 second'
        where request_type='enhance_equipment' returning request_id) select count(*) from prior`),3)
    for(const kind of ['success','failure','success']) await hit(kind)
    assert.equal(await snapshot(3,956,1),first)
    assert.deepEqual(await stored(),[[0,second,1]])
    assert.deepEqual(await one(`select jsonb_build_array(s.total_attempts,r.run_statistics->'attempt_count',
        (select count(*) from processed_requests where request_type='swap_equipment'),
        (select count(*) from processed_requests where request_type='enhance_equipment'))
        from game_runs r join player_statistics s using(player_id)`),[6,6,1,6])
}
