// CORE-09a·09b·11, CUR-15. 공개 RPC의 동일 ID와 새 ID를 구분한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({exec,rows,one,prepare,request,save,snapshot,level,reconnect,shop,equip,enhance,draw,chooseRoll})=>{
    async function settle(send,expected=null){
        const response=await send()
        assert.deepEqual([response.success,response.error_code],[expected===null,expected])
        const replay=async()=>{
            const before=await snapshot()
            assert.deepEqual(await send(),response)
            assert.deepEqual(await snapshot(),before)
        }
        await replay()
        return {response,replay}
    }
    const balance=()=>one("select _currency_snapshot(auth.uid())")
    const payload=async()=>({equipment_id:(await save()).equipment_state.instance_id,buff_timer:null})
    const stock=async()=>{
        const r=(await save()).relic_state.find(x=>x.relic_id==='R12')
        return [r.trigger_progress,r.free_stock]
    }
    async function chargeSetup(){
        await level(10,10000,4)
        await shop(['R12','R01','R03'])
        const buy=await settle(await prepare('purchase_relic',{slot_index:0,relic_id:'R12',
            shop_version:(await save()).shop_state.shop_version,replace_relic_slot:null}))
        assert.equal((await save()).current_ether,0)
        await enhance('success')
        await enhance('success')
        assert.deepEqual(await stock(),[2,0])
        return buy
    }
    async function paidChargeRollback(){
        const buy=await chargeSetup()
        const hit=await payload()
        const failed=await prepare('enhance_equipment',hit)
        const before=await snapshot()
        // 무료 적립을 쓰는 시점에 이미 지불·대성공 환급이 끝났는지 확인한다.
        await exec(`create function pg_temp.reject_charge() returns trigger language plpgsql as $$
            begin
                if new.current_gold<>9923 then raise exception 'wrong balance'; end if;
                raise exception using errcode='P0001',message='INVALID_RELIC';
            end $$;
            create trigger reject_charge after update of relic_state on game_saves for each row
              when (new.relic_state @> '[{"relic_id":"R12","free_stock":1}]')
              execute function pg_temp.reject_charge()`)
        await draw(.001,.002)
        const rejected=await settle(failed,'INVALID_RELIC')
        await exec('drop trigger reject_charge on game_saves')
        const after=await snapshot()
        assert.equal(after.processed_requests.length,before.processed_requests.length+1)
        const errors=after.processed_requests.filter(x=>x.to_jsonb.request_id===rejected.response.request_id)
        assert.deepEqual(errors.map(x=>x.to_jsonb.response_data),[rejected.response])
        after.processed_requests=after.processed_requests.filter(x=>!errors.includes(x))
        assert.deepEqual(after,before)
        await rejected.replay()
        const initial=await balance()
        await draw(.001,.002)
        const paid=await settle(await prepare('enhance_equipment',hit))
        const r=paid.response.result
        assert.equal(r.final_result,'great_success')
        assert(r.actual_cost>0)
        assert.equal(r.refund_gold,Math.round(r.actual_cost*.3))
        assert.deepEqual(await stock(),[0,1])
        const charged=await balance()
        assert.deepEqual([initial.gold,r.actual_cost,r.refund_gold,charged.gold],[9945,31,9,9923])
        for(const key of ['run_stats','lifetime_stats']){
            const {gold_spent,gold_earned}=initial[key]
            assert.deepEqual(charged[key],{...initial[key],gold_spent:gold_spent+31,gold_earned:gold_earned+9})
        }
        assert.deepEqual(await rows(`select change_type,delta_amount from currency_logs
            where source_event_id=(select event_id from enhancement_logs order by event_sequence desc limit 1)
            order by event_sequence`),[{change_type:'enhance',delta_amount:-31},
            {change_type:'great_success_refund',delta_amount:9}])
        await reconnect()
        await buy.replay()
        await paid.replay()
        assert.deepEqual(await stock(),[0,1])
        await chooseRoll('success')
        const free=await settle(await prepare('enhance_equipment',await payload()))
        assert.deepEqual([free.response.result.free_source,free.response.result.actual_cost],['R12',0])
        assert.deepEqual(await stock(),[0,0])
        assert.deepEqual(await balance(),charged)
        await reconnect()
        await free.replay()
        await paid.replay()
        await rejected.replay()
        assert.deepEqual(await stock(),[0,0])
    }
    async function chargedReplacement(){
        const buy=await chargeSetup()
        await request('update_target_level',{target_level:60,is_enabled:true})
        await chooseRoll('success')
        const paid=await settle(await prepare('enhance_equipment',await payload()))
        assert.deepEqual(await stock(),[0,1])
        // 기존 game-flow/verify.sql의 회차 휘발 상태에 실제 적립한 R12와 영구 안내를 결합한다.
        await exec(`update game_saves set destruction_buffs=jsonb_build_array(jsonb_build_object(
            'instance_id',gen_random_uuid(),'buff_id','B01','level',1,'acquired_order',1,'granted_uses',2,'remaining_uses',2)),
            pending_effects='[{"effect_id":"SB02","owner_type":"player","remaining_uses":1,"acquired_order":2}]';
            update player_progress set presentation_state='{"codex_cover_seen":true}'`)
        const progress=()=>one(`select jsonb_build_array(target_level,target_enabled,tutorial_state,presentation_state)
            from player_progress`)
        const kept=await progress()
        const old=await save()
        const prior=await balance()
        const delayed=await prepare('enhance_equipment',await payload())
        const duplicate=await prepare('start_game',{execution_id:id()})
        const start=await settle(await prepare('start_game',{execution_id:id()}))
        await settle(duplicate,'INVALID_GAME_STATE')
        await settle(delayed,'INVALID_GAME_STATE')
        const fresh=await save()
        assert.notEqual(fresh.run_id,old.run_id)
        assert.notEqual(fresh.equipment_state.instance_id,old.equipment_state.instance_id)
        assert.deepEqual([fresh.save_version,fresh.current_level,fresh.relic_state,fresh.pending_effects,
            fresh.destruction_buffs,fresh.inventory_state],[old.save_version+1,0,[],[],[],[]])
        assert.deepEqual(await progress(),kept)
        const next=await balance()
        assert.deepEqual([next.gold,next.ether,next.run_stats.gold_earned,next.run_stats.gold_spent,
            next.run_stats.ether_spent,next.run_stats.sale_ether_earned],[1000,0,1000,0,0,0])
        assert.deepEqual(next.lifetime_stats,{...prior.lifetime_stats,gold_earned:prior.lifetime_stats.gold_earned+1000})
        assert.deepEqual(await one(`select jsonb_build_array(total_runs,total_abandons,total_game_overs,
            (select count(*) from game_runs where status='replaced'),(select run_id from save_backups))
            from player_statistics`),[2,0,0,1,old.run_id])
        // 교체 전 백업은 다음 동일 회차 저장까지 남지만 새 회차를 복구할 수 없다.
        await exec(`savepoint stale_run; update game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}'`)
        const damaged=await request('load_game',{mode:'check',execution_id:id()},{load:true,success:false})
        assert.deepEqual([damaged.error_code,damaged.state_changes.save_recovery],['SAVE_FAILED','unavailable'])
        assert.equal((await save()).run_id,fresh.run_id)
        await exec('rollback to stale_run; release stale_run')
        await reconnect()
        await paid.replay()
        await start.replay()
        await buy.replay()
        assert.deepEqual(await balance(),next)
    }
    // SEL-EX-02·EQ-TC-28. PGlite 한 연결에서 같은 버전의 두 요청을 양쪽 순서로 처리한다.
    async function inheritedOrder(sellFirst){
        await level(80,10000000)
        for(const [slot,relic] of ['R08','R14','R17'].entries()) await equip(relic,slot,1)
        await enhance('destroy')
        await reconnect()
        const before=await save()
        const active=before.equipment_state.instance_id
        const pending=g=>g.pending_effects.filter(x=>x.effect_id==='SB04').length
        assert.deepEqual([before.current_level,before.equipment_state.initial_level,pending(before)],[40,40,1])
        const sell=await prepare('sell_equipment',{equipment_id:active})
        const hit=await prepare('enhance_equipment',await payload())
        const winner=await settle(sellFirst?sell:hit)
        const committed=await save()
        const stale=await settle(sellFirst?hit:sell,'VERSION_CONFLICT')
        assert.deepEqual(await save(),committed)
        assert.deepEqual([committed.save_version,pending(committed),committed.current_ether,
            committed.shop_state.shop_version],[before.save_version+1,0,before.current_ether,before.shop_state.shop_version])
        const r=winner.response.result
        if(sellFirst){
            assert.deepEqual([r.total_gold,r.total_ether,r.is_shop_refreshed,committed.current_gold,
                committed.current_level,committed.equipment_state.instance_id],[0,0,false,before.current_gold,0,r.new_equipment_id])
            assert.notEqual(r.new_equipment_id,active)
        }else{
            assert.deepEqual([r.final_result,r.synergy_changes.consumed,committed.equipment_state.instance_id,
                committed.current_gold],['great_success',['SB04'],active,before.current_gold-r.actual_cost+r.refund_gold])
            assert(committed.current_level>40)
        }
        await reconnect()
        await stale.replay()
        await winner.replay()
        const restored=await save()
        assert.deepEqual([restored.equipment_state,restored.current_gold,pending(restored)],
            [committed.equipment_state,committed.current_gold,0])
        assert.deepEqual(await one(`select jsonb_build_array(
            (select count(*) from sale_logs),(select count(*) from enhancement_logs),
            (select count(*) from currency_logs where change_type='sale'))`),[Number(sellFirst),sellFirst?1:2,0])
    }
    // SEL-TC-41·EQ-TC-37의 경고 UI는 제외하고 판매 확정과 최종 강화가 같은 +99를 지목한다.
    async function finalOrder(sellFirst){
        await level(98,100000000)
        await enhance('success')
        const g=await save()
        const equipment_id=g.equipment_state.instance_id
        assert.equal(g.play_state.paused_equipment_id,equipment_id)
        const sell=await prepare('sell_equipment',{equipment_id})
        const final=await prepare('enhance_final',{equipment_id,attempt_id:id(),buff_timer:null})
        if(!sellFirst) await draw(.18,.22)
        const winner=await settle(sellFirst?sell:final)
        const committed=await save()
        const stale=await settle(sellFirst?final:sell,'VERSION_CONFLICT')
        assert.deepEqual(await save(),committed)
        assert.equal(committed.save_version,g.save_version+1)
        const r=winner.response.result
        if(sellFirst){
            assert(r.total_gold>0)
            assert.deepEqual([committed.current_level,committed.current_gold,committed.current_ether,
                committed.shop_state.shop_version,committed.equipment_state.instance_id],
                [0,g.current_gold+r.total_gold,17,g.shop_state.shop_version+1,r.new_equipment_id])
            assert.notEqual(r.new_equipment_id,equipment_id)
            await reconnect()
        }else{
            assert.deepEqual([r.is_cleared,committed.current_level,committed.current_gold,committed.current_ether,
                committed.shop_state.shop_version],[true,100,g.current_gold,g.current_ether,g.shop_state.shop_version])
            await request('start_game',{execution_id:id()},{load:true})
        }
        await winner.replay()
        await stale.replay()
        assert.deepEqual(await one(`select jsonb_build_array(total_clears,(select count(*) from sale_logs),
            (select count(*) from enhancement_logs where is_final),
            (select count(*) from currency_logs where change_type='sale'))
            from player_statistics`),sellFirst?[0,1,0,2]:[1,0,1,0])
    }
    return [paidChargeRollback,chargedReplacement,
        function finalSaleFirst(){return finalOrder(true)},
        function finalHitFirst(){return finalOrder(false)},
        function inheritedSaleFirst(){return inheritedOrder(true)},
        function inheritedHitFirst(){return inheritedOrder(false)}]
}
