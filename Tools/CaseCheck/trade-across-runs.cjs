// CORE-11. 세션은 유지하고 회차만 교체한다. 같은 본문의 첫 도착과 확정 요청 재전송을 구분한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({one,prepare,request,save,snapshot,level,shop,equip,events,lost})=>
async function tradeAcrossRuns(){
    const retries=[],delayed=[]
    async function commit(name,payload){
        const before=await save()
        delayed.push(await prepare(name,payload))
        const retry=await lost(name,payload)
        await retry()
        retries.push(retry)
        const after=await save()
        assert.equal(after.save_version,before.save_version+1)
        return after
    }
    async function store(lv,slot_index=0){
        const g=await save()
        await level(lv,g.current_gold,g.current_ether)
        const equipment_id=(await save()).equipment_state.instance_id
        await request('store_equipment',{slot_index,equipment_id})
        return equipment_id
    }
    // +1 다섯 칸 중 한 칸을 선판매로 교체한 뒤 나머지와 함께 판매한다.
    const ids=[]
    for(let slot=0;slot<5;slot++) ids.push(await store(1,slot))
    await level(1,1000)
    const held=(await save()).equipment_state.instance_id
    const full=await commit('store_equipment',{slot_index:4,equipment_id:held,sell_equipment_id:ids[4]})
    assert.equal(full.current_gold,1011)
    assert.notEqual(full.equipment_state.instance_id,held)
    ids[4]=held
    const batch=await commit('sell_equipment_batch',{equipment_ids:ids})
    assert.deepEqual([batch.current_gold,batch.current_ether,batch.inventory_state],[1066,0,[]])
    const target=await store(21)
    await level(22,batch.current_gold,6)
    const original=await save()
    const swapped=await commit('swap_equipment',{slot_index:0,equipment_id:target})
    assert.equal(swapped.equipment_state.instance_id,target)
    assert.equal(swapped.inventory_state[0].instance_id,original.equipment_state.instance_id)
    assert.equal(await events('equipment_swap'),1)
    const sold=await commit('sell_equipment',{equipment_id:target})
    assert.deepEqual([sold.current_level,sold.current_gold,sold.current_ether,sold.shop_state.shop_version],
        [0,2616,8,original.shop_state.shop_version+1])
    assert.deepEqual(await one(`select jsonb_build_array(count(*),count(distinct equipment_instance_id),
        count(*) filter(where is_batch)) from sale_logs`),[7,7,5])

    // 같은 칸을 두 번 교체해 차감과 반환을 모두 만든다.
    for(const [slot,r] of ['R01','R06','R02','R04','R05'].entries()) await equip(r,slot,1)
    await shop(['R17','R07','R03'])
    const buy=(slot_index,relic_id)=>commit('purchase_relic',{slot_index,relic_id,
        shop_version:sold.shop_state.shop_version,replace_relic_slot:2})
    const paid=await buy(0,'R17')
    assert.equal(paid.current_ether,0)
    const refunded=await buy(1,'R07')
    assert.equal(refunded.current_ether,3)
    assert.deepEqual([await events('relic_purchase'),await events('relic_remove'),await events('synergy_activated')],[2,2,1])
    assert.deepEqual(await one(`select jsonb_agg(delta_amount order by event_sequence) from currency_logs
        where currency_type='ether' and change_type in ('sale','relic_purchase','relic_refund')`),[2,-8,3])

    await request('start_game',{execution_id:id()})
    const fresh=await save()
    assert.notEqual(fresh.run_id,original.run_id)
    // S01 최초 등록의 다음 회차 보너스 1개만 남는다.
    assert.equal(await one("select _codex_growth(auth.uid())->'ether_bonus'"),1)
    assert.deepEqual([fresh.current_gold,fresh.current_ether,fresh.inventory_state,fresh.relic_state],[1000,1,[],[]])
    for(const retry of retries) await retry()
    // 새 회차에서 같은 위치가 다른 장비와 유물을 가리키도록 한다.
    await equip('R05',2,1)
    const replacement=await store(10)
    const current=await save()
    assert.equal(current.inventory_state[0].instance_id,replacement)
    for(const retry of retries.reverse()) await retry()

    // 이전 회차에서 준비만 했던 요청은 거절 응답 한 행 외에 아무 것도 바꾸지 않는다.
    for(const send of delayed){
        const before=await snapshot()
        const denied=await send()
        assert.deepEqual([denied.success,denied.error_code],[false,'INVALID_GAME_STATE'])
        assert.deepEqual(await send(),denied)
        const after=await snapshot()
        const added=after.processed_requests.filter(row=>row.to_jsonb.request_id===denied.request_id)
        assert.deepEqual(added.map(row=>row.to_jsonb.response_data),[denied])
        after.processed_requests=after.processed_requests.filter(row=>row.to_jsonb.request_id!==denied.request_id)
        assert.deepEqual(after,before)
    }
    assert.deepEqual(await save(),current)
}
