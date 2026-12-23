// QA08의 거래 직전 상태만 준비한다. 판매·보관·이어하기는 공개 RPC를 사용한다.
const assert=require('node:assert/strict')

module.exports=({one,prepare,request,save,snapshot,level,load,events,chooseRoll})=>{
    async function trade(name,payload){
        const send=await prepare(name,payload)
        const first=await send()
        assert(first.success,first.error_code)
        const retry=async()=>{
            const before=await snapshot()
            assert.deepEqual(await send(),first)
            assert.deepEqual(await snapshot(),before,name+' replay')
        }
        await retry()
        return {result:first.result,retry}
    }
    async function scenario(fullEther,batchEther,initial=0){
        const levels=[1,2,1,1,1]
        if(batchEther) levels[0]=levels[2]=15
        if(fullEther) levels[4]=15
        const ids=[]
        for(const [slot_index,lv] of levels.entries()){
            await level(lv,904,initial)
            const equipment_id=(await save()).equipment_state.instance_id
            ids.push(equipment_id)
            await request('store_equipment',{slot_index,equipment_id})
        }
        await level(1,904,initial)
        const before=await save()
        const held=before.equipment_state.instance_id
        const full=await trade('store_equipment',{slot_index:4,equipment_id:held,sell_equipment_id:ids[4]})
        const issued=full.result.new_equipment_id
        assert(issued && ![held,...ids].includes(issued))
        const selected=[...ids.slice(0,4),held]
        const single=fullEther?525:11
        const bulk=batchEther?1095:67
        const reward=Number(fullEther)
        const received=batchEther?Math.min(2,999-initial):0
        const overflow=batchEther?2-received:0
        function receipt(sale,gold,ether,sold){
            assert.deepEqual([sale.total_gold,sale.total_ether,sale.is_shop_refreshed],[gold,ether,ether>0])
            assert.deepEqual(sale.sold.map(x=>x.equipment_id).sort(),[...sold].sort())
        }
        receipt(full.result.sale,single,reward,[ids[4]])
        async function check(done){
            const g=await save()
            const ether=reward+(done?received:0)
            const auto=Number(ether>0)
            assert.deepEqual([g.run_id,g.equipment_state.instance_id,g.current_level,g.current_gold,g.current_ether],
                [before.run_id,issued,0,904+single+(done?bulk:0),initial+ether])
            assert.deepEqual(g.inventory_state.map(x=>[x.slot_index,x.instance_id,x.current_level])
                .sort((a,b)=>a[0]-b[0]),done?[]:selected.map((id,i)=>[i,id,i===4?1:levels[i]]))
            assert.equal(g.shop_state.shop_version,before.shop_state.shop_version+auto)
            if(!auto) assert.deepEqual(g.shop_state,before.shop_state)
            assert.equal(await one("select _currency_snapshot(auth.uid())#>'{run_stats,sale_ether_earned}'"),ether)
            assert.equal(await events('equipment_batch_sell'),Number(done))
            assert.deepEqual(await one(`select jsonb_build_array(count(*),count(distinct equipment_instance_id),
                count(distinct batch_id),sum(final_price),sum(ether_earned)) from sale_logs`),
                [done?6:1,done?6:1,Number(done),single+(done?bulk:0),ether+(done?overflow:0)])
            assert.deepEqual(await one(`select jsonb_build_array(count(*) filter(where currency_type='gold'),
                count(*) filter(where currency_type='ether')) from currency_logs where change_type='sale'`),
                [done?2:1,auto])
            if(auto) assert.deepEqual(await one(`select jsonb_build_array(amount_before,delta_amount,
                amount_after,lost_amount) from currency_logs where change_type='sale' and currency_type='ether'`),
                [initial,ether,initial+ether,overflow])
            assert.deepEqual(await one(`select jsonb_build_array(count(*),count(*) filter(
                where event_data->'products' @> '[{"grade":"common"}]')) from game_events
                where event_type='shop_generated' and event_data->>'reason'='auto'`),[auto,auto])
            return g.save_version
        }
        assert.equal(await check(false),before.save_version+1)
        await load('resume')
        await full.retry()
        const version=await check(false)
        const batch=await trade('sell_equipment_batch',{equipment_ids:selected})
        receipt(batch.result,bulk,received,selected)
        assert.equal(batch.result.ether_overflow,overflow)
        assert.equal(await check(true),version+1)
        await load('resume')
        await full.retry()
        await batch.retry()
        await check(true)
        if(overflow){
            // 같은 위치에 다른 장비를 보관한 뒤에도 과거 거래가 새 장비를 제거할 수 없다.
            await level(1,904+single+bulk,999)
            await request('store_equipment',{slot_index:4,equipment_id:issued})
            await batch.retry()
            await full.retry()
            assert.deepEqual((await save()).inventory_state.map(x=>[x.slot_index,x.instance_id]),[[4,issued]])
        }
    }
    async function targetSale(target){
        const pause=target===99
        const gold=pause?100000000:1000000
        const stored=[]
        for(let slot_index=0;slot_index<5;slot_index++){
            await level(10+slot_index,gold)
            const equipment_id=(await save()).equipment_state.instance_id
            stored.push([slot_index,equipment_id,10+slot_index])
            await request('store_equipment',{slot_index,equipment_id})
        }
        await level(target-1,gold)
        await request('update_target_level',{target_level:target,is_enabled:true})
        const before=await save()
        const equipment_id=before.equipment_state.instance_id
        await chooseRoll('success')
        const hit=await trade('enhance_equipment',{equipment_id,buff_timer:null})
        const {actual_cost,level_after,auto_action}=hit.result
        assert.deepEqual([actual_cost,level_after,auto_action.type],
            [pause?113889:67,target,pause?'paused':'sold'])
        const active=(await save()).equipment_state.instance_id
        assert.equal(active===equipment_id,pause)
        if(!pause){
            const sale=auto_action.sale
            assert.deepEqual([sale.total_gold,sale.total_ether,sale.is_shop_refreshed],[1550,2,true])
        }
        async function verify(bulk){
            const g=await save()
            assert.deepEqual([g.run_id,g.equipment_state.instance_id,g.current_level,g.current_gold,g.current_ether],
                [before.run_id,active,pause?99:0,pause?99886111:bulk?1002912:1001483,pause?0:2])
            if(pause) assert.equal(g.play_state.paused_equipment_id,equipment_id)
            assert.deepEqual(g.inventory_state.map(x=>[x.slot_index,x.instance_id,x.current_level])
                .sort((a,b)=>a[0]-b[0]),bulk?[]:stored)
            assert.equal(g.shop_state.shop_version,before.shop_state.shop_version+Number(!pause))
            assert.deepEqual(await one(`select jsonb_build_array(
                (select count(*) from enhancement_logs),count(*) filter(where is_auto),
                count(*) filter(where is_batch),count(distinct batch_id),coalesce(sum(final_price),0),
                coalesce(sum(ether_earned),0)) from sale_logs`),
                [1,Number(!pause),bulk?5:0,Number(bulk),pause?0:bulk?2979:1550,pause?0:2])
            return g.save_version
        }
        assert.equal(await verify(false),before.save_version+1)
        await load('resume')
        await hit.retry()
        const version=await verify(false)
        if(pause) return
        const batch=await trade('sell_equipment_batch',{equipment_ids:stored.map(x=>x[1])})
        assert.deepEqual([batch.result.total_gold,batch.result.total_ether,batch.result.is_shop_refreshed],[1429,0,false])
        assert.equal(await verify(true),version+1)
        await load('resume')
        await batch.retry()
        await hit.retry()
        await verify(true)
    }
    return [
        function autoSaleResume(){return targetSale(21)},
        function autoPauseResume(){return targetSale(99)},
        function qa08Sale(){return scenario(false,false)},
        function firstEtherFull(){return scenario(true,false)},
        function firstEtherBatch(){return scenario(false,true)},
        function partialEtherBatch(){return scenario(false,true,998)}
    ]
}
