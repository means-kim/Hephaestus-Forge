// remaining.cjs 전용. SQL 예외가 난 공개 요청의 ID·회차·버전·본문을 그대로 재사용한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({exec,rows,one,prepare,request,save,snapshot,level,reconnect,events,shop,equip,pause,enhance})=>{
    async function interrupt(send,condition){
        const before=await snapshot()
        await exec(`savepoint trade_fault;
            create function pg_temp.stop_trade() returns trigger language plpgsql as $$
            begin raise exception using errcode='ZX003',message='trade interrupted'; end $$;
            create trigger stop_trade after update on game_saves for each row
                when (${condition}) execute function pg_temp.stop_trade()`)
        try {
            await assert.rejects(send(),{code:'ZX003',message:'trade interrupted'})
        } finally {await exec('rollback to trade_fault; release trade_fault')}
        assert.deepEqual(await snapshot(),before,'SQL 실패 후 원복')
    }
    async function retry(send,before){
        const answer=await send()
        assert.equal(answer.success,true,answer.error_code)
        assert.equal(answer.save_version,before.save_version+1)
        assert.deepEqual(await one('select snapshot from save_backups'),before)
        const after=await snapshot()
        assert.deepEqual(await send(),answer)
        assert.deepEqual(await snapshot(),after)
        await reconnect()
        const resumed=await snapshot()
        assert.deepEqual(await send(),answer)
        assert.deepEqual(await snapshot(),resumed)
        return answer
    }
    async function fill(slot_index,lv){
        await level(lv,1000,0)
        const equipment_id=(await save()).equipment_state.instance_id
        await request('store_equipment',{slot_index,equipment_id})
        return equipment_id
    }
    async function swapFailure(){
        const target=await fill(4,99)
        await level(15,1000)
        const active=(await save()).equipment_state.instance_id
        const buff={instance_id:id(),buff_id:'B04',level:1,acquired_order:1,remaining_uses:1,equipment_instance_id:active}
        await rows('update game_saves set highest_level=99,current_combo=3,destruction_buffs=$1',[JSON.stringify([buff])])
        const before=await save()
        const payload={slot_index:4,equipment_id:target}
        const send=await prepare('swap_equipment',payload)
        // 귀속 버프 제거와 장비 교환이 끝났지만 콤보 초기화 전인 지점.
        await interrupt(send,`new.current_level=99 and new.current_combo=3 and new.destruction_buffs='[]'
            and new.inventory_state#>>'{0,instance_id}'=old.equipment_state->>'instance_id'`)
        await retry(send,before)
        const g=await save()
        assert.deepEqual([g.equipment_state.instance_id,g.play_state.paused_equipment_id,g.current_combo,
            g.inventory_state[0].slot_index,g.inventory_state[0].instance_id,g.destruction_buffs],
            [target,target,0,4,active,[]])
        assert.equal(await events('equipment_swap'),1)
        assert.equal(await events('buff_removed'),1)
        assert.equal(await one('select count(*) from sale_logs'),0)
        const stale=await request('swap_equipment',payload,{success:false})
        assert.equal(stale.error_code,'INVALID_EQUIPMENT')
        assert.deepEqual(await save(),g)
    }
    async function fullStoreFailure(){
        const ids=[]
        for(let i=0;i<5;i++) ids.push(await fill(i,20))
        await level(20,1000)
        const before=await save()
        const active=before.equipment_state.instance_id
        const sold=ids[2]
        const send=await prepare('store_equipment',{slot_index:2,equipment_id:active,sell_equipment_id:sold})
        // 선판매 대금 지급 뒤 신규 장비 발급까지 끝난 시점에 실패한다.
        await interrupt(send,`old.equipment_state='{}' and new.equipment_state ? 'instance_id'
            and jsonb_array_length(new.inventory_state)=5 and new.current_ether=2 and new.current_gold>1000`)
        const answer=await retry(send,before)
        const g=await save()
        assert.equal(answer.result.action,'sell_and_store')
        assert.equal(g.equipment_state.instance_id,answer.result.new_equipment_id)
        assert(![active,...ids].includes(g.equipment_state.instance_id))
        ids[2]=active
        assert.deepEqual(g.inventory_state.map(x=>x.instance_id),ids)
        assert.equal(g.current_gold,1000+answer.result.sale.total_gold)
        assert.equal(g.current_ether,2)
        assert.deepEqual(await rows('select equipment_instance_id from sale_logs'),[{equipment_instance_id:sold}])
        assert.equal(await one("select count(*) from currency_logs where change_type='sale'"),2)
    }
    async function chargeFailure(){
        await pause()
        await exec('update game_saves set current_ether=8')
        await shop(['R18','R01','R03'])
        const before=await save()
        const payload={shop_version:before.shop_state.shop_version,slot_index:0,relic_id:'R18'}
        const send=await prepare('purchase_relic',payload)
        // 빈 슬롯 결제 후 R18의 최초 충전 2회가 기록된 지점.
        await interrupt(send,`new.current_ether=0 and old.relic_state @> '[{"relic_id":"R18","current_charges":0}]'
            and new.relic_state @> '[{"relic_id":"R18","current_charges":2}]'`)
        const bought=await retry(send,before)
        const equipped=await save()
        assert.equal(equipped.current_ether,0)
        assert.equal(equipped.relic_state.length,1)
        assert.equal(equipped.relic_state[0].current_charges,2)
        const hit=await enhance('destroy',true)
        assert.equal(hit.result.protection.source_id,'R18')
        const used=await snapshot()
        assert.deepEqual(await send(),bought)
        assert.deepEqual(await snapshot(),used)
        assert.equal((await save()).relic_state[0].current_charges,1)
        assert.equal(await events('relic_purchase'),1)
        assert.equal(await events('relic_remove'),0)
        assert.deepEqual(await rows("select delta_amount from currency_logs where change_type='relic_purchase'"),
            [{delta_amount:-8}])
    }
    async function unequipFailure(){
        await equip('R01',0,1)
        await equip('R06',1,1)
        await equip('R17',2,8)
        await exec('update game_saves set current_ether=0')
        await shop(['R07','R02','R03'])
        const before=await save()
        const payload={shop_version:before.shop_state.shop_version,slot_index:0,relic_id:'R07',replace_relic_slot:2}
        const send=await prepare('purchase_relic',payload)
        // 차액 지급과 R17 제거가 끝나고 아직 R07은 장착되지 않은 시점.
        await interrupt(send,`new.current_ether=3 and old.relic_state @> '[{"relic_id":"R17","slot_index":2}]'
            and jsonb_array_length(new.relic_state)=2 and not new.relic_state @> '[{"relic_id":"R17"}]'`)
        const answer=await retry(send,before)
        assert.deepEqual([answer.result.refund,answer.result.price],[4,1])
        const g=await save()
        assert.equal(g.current_ether,3)
        assert.deepEqual(g.relic_state.map(x=>x.relic_id),['R01','R06','R07'])
        assert.equal(g.shop_state.products[0].is_purchased,true)
        const rejected=await request('purchase_relic',payload,{success:false,replay:true})
        assert.equal(rejected.error_code,'SHOP_CHANGED')
        assert.deepEqual(await save(),g)
        assert.equal(await events('relic_remove'),1)
        assert.equal(await events('relic_purchase'),1)
        assert.equal(await events('synergy_activated'),1)
        assert.deepEqual(await rows("select delta_amount from currency_logs where change_type='relic_refund'"),
            [{delta_amount:3}])
    }
    return [swapFailure,fullStoreFailure,chargeFailure,unequipFailure]
}
