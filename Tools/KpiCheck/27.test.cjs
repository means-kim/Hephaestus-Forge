module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'game_over');
        call play(2,1,'cleared');
        call play(3,2,'game_over');
        call play(4,3,'in_progress');
        update game_runs set game_version_id='qa2' where run_id=md5('run4')::uuid;
        call event_at(1,10,'shop_open');
        call event_at(2,10,'shop_open');
        call event_at(2,20,'relic_purchase');
        call event_at(2,25,'relic_purchase');
        call event_at(2,25,'relic_remove');
        call event_at(1,10,'synergy_activated','S01');
        call event_at(1,40,'synergy_deactivated','S01');
        call event_at(1,550,'synergy_activated','S02');
        call event_at(4,1,'synergy_activated','S02');
        call event_at(1,30,'buff_acquired');
        call event_at(1,40,'buff_acquired');
        call event_at(1,50,'buff_consumed');
        call event_at(1,80,'buff_removed');
        call event_at(1,1,'tutorial_completed');
        call event_at(2,1,'tutorial_skip');
        call event_at(3,1,'tutorial_skip');
        call event_at(1,10,'mouse_enhance');
        call event_at(1,11,'keyboard_enhance');
        call event_at(1,11,'enhance_blocked');
        call event_at(1,20,'codex_registered','A');
        call event_at(2,30,'codex_registered','A');
        call event_at(2,40,'codex_registered','B');
        call event_at(2,50,'codex_completed');
        call event_at(2,60,'codex_completed');
        call send_attempt(1,md5('save1')::uuid,'update_play_state',1,0,null);
        call send_attempt(1,md5('save1')::uuid,'update_play_state',2,2000,2100);
        call send_attempt(1,md5('save2')::uuid,'update_play_state',1,10000,null);
        insert into error_logs(event_id,run_id,event_source,occurred_at,analytics_player_id,system_type,error_type)
        select gen_random_uuid(),run_id,'client',occurred_at,analytics_player_id,'test','test'
        from game_events cross join generate_series(1,2) where run_id=md5('run1')::uuid and event_type='run_start';
        insert into currency_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,
            occurred_at,elapsed_ms,active_ms,source_event_id,currency_type,change_type,amount_before,
            delta_amount,amount_after,lost_amount,source_system)
        select gen_random_uuid(),run_id,analytics_player_id,'server',2,occurred_at,0,0,event_id,
            currency,kind,100,delta,100+delta,lost,'fixture'
        from game_events cross join (values ('gold','earn',90,10),('gold','refund',10,0),
            ('gold','spend',-40,0),('ether','earn',20,0)) x(currency,kind,delta,lost)
        where run_id=md5('run1')::uuid and event_type='run_start';
        insert into sale_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,occurred_at,
            elapsed_ms,active_ms,equipment_instance_id,equipment_id,sale_level,equipment_grade,initial_level,
            equipment_attempts,equipment_total_cost,base_price,final_price,ether_earned,gold_before,gold_after,
            sale_source,is_auto,is_batch,has_reward)
        select gen_random_uuid(),run_id,analytics_player_id,'server',2,occurred_at,0,0,gen_random_uuid(),
            'qa',10,'qa',0,1,cost,200,200,0,0,paid,'fixture',false,batch,true
        from game_events cross join (values (20,60,false),(80,90,false),(0,10,false),(10,100,true)) x(cost,paid,batch)
        where run_id=md5('run1')::uuid and event_type='run_start';
    `)
    const version = (rows, id='qa') => rows.find(r => r.cohort.game === id)
    const economy = await query('27-economy.sql')
    const e = version(economy)
    // 획득 90+환급 10, 지출 40, 상한 소실 10. 개별 유상 판매 (150-100)/100.
    assert.deepEqual([+e.gained,+e.spent,+e.lost,+e.spend_pct,e.by_change.refund.gained],[100,40,10,40,10])
    assert.deepEqual([e.items,e.roi_items,e.batch_items,e.zero_cost_items,+e.roi_pct],[4,2,1,1,50])
    assert.equal(version(economy,'qa2').roi_pct,null)
    const actions = await query('27-actions.sql')
    const a = version(actions)
    // 방문 2회차 중 1회차 구매, 구매 2건 중 교체 1건. 시너지 30초, 50초.
    assert.deepEqual([a.visits,+a.conversion_pct,+a.removal_pct,a.activations,a.measured,
        +a.mean_seconds,a.median_seconds,+a.buff_event_pct,a.buff_quantity_pct],[2,50,50,1,2,40,40,50,null])
    assert.deepEqual([a.first_runs,+a.tutorial_pct,+a.skip_pct,+a.blocked_pct],[2,50,50,50])
    const empty = version(actions,'qa2')
    assert.deepEqual([empty.mean_seconds,empty.conversion_pct,empty.blocked_pct],[null,null,null])
    // 횟수형 5회 중 2회 소모. 시간형, 다른 회차의 같은 ID, 지급 없는 소모는 수량에서 제외한다.
    await db.exec(`
        update game_events set event_data=case event_sequence
            when 30 then '{"instance_id":"one","granted_uses":5}'::jsonb
            when 40 then '{"instance_id":"two","duration_ms":3000}'::jsonb
            when 50 then '{"instance_id":"one","before_uses":5,"after_uses":3}'::jsonb end
            where event_type in ('buff_acquired','buff_consumed');
        call event_at(2,51,'buff_consumed');
        update game_events set event_data='{"instance_id":"one","before_uses":3,"after_uses":2}'
            where event_type='buff_consumed' and event_sequence=51;
    `)
    const units=version(await query('27-actions.sql'))
    assert.deepEqual([units.measured_buffs,+units.granted_uses,+units.consumed_uses,
        +units.buff_event_pct,+units.buff_quantity_pct],[1,5,2,100,40])
    const codex = await query('27-codex.sql',['{"qa":{"qa":2}}'])
    const c = version(codex)
    // 2/2와 0/2, 첫 회차 600초 + 다음 회차 첫 완성 50초.
    assert.deepEqual([c.people,+c.registrations,+c.mean_collection_pct,c.timed_completions,+c.mean_seconds],[2,2,50,1,650])
    assert.equal(version(codex,'qa2').mean_collection_pct,null)
    const stability = await query('27-stability.sql')
    const s = version(stability)
    assert.deepEqual([s.runs,s.affected,+s.errors,+s.saves,+s.saved,+s.save_pct,s.prelogin_error_pct],
        [3,1,2,2,1,50,null])
    assert.equal(version(stability,'qa2').save_pct,null)

    // 같은 요청의 소모와 발동은 각 한 건이다. 미리보기·제거·비참여 구간을 발동으로 보충하지 않는다.
    await db.exec(`
        call event_at(1,101,'buff_acquired','B05');
        call event_at(1,102,'buff_consumed','B05');
        call event_at(1,103,'buff_triggered','B05');
        call event_at(1,104,'buff_triggered','B02');
        call event_at(1,105,'buff_removed','B02');
        call event_at(1,106,'buff_triggered','B07');
        call event_at(1,107,'synergy_triggered','S05');
        call event_at(1,108,'synergy_triggered','S05');
        call event_at(1,109,'synergy_triggered','S05');
        call event_at(1,110,'synergy_triggered','S06');
        update game_events set event_data=case event_sequence
            when 101 then '{"instance_id":"gap","granted_uses":5}'::jsonb
            when 102 then '{"instance_id":"gap","before_uses":3,"after_uses":2}'::jsonb
            when 107 then '{"granted":"SB04","inherited_level":25}'::jsonb
            when 108 then '{"consumed":"SB04"}'::jsonb
            when 109 then '{"rate_delta":{"destroy":-0.01}}'::jsonb
            when 110 then '{"preserved_combo":2}'::jsonb else event_data end
            where event_sequence between 101 and 110 and run_id=md5('run1')::uuid;
        update game_events set request_id=md5('hit')::uuid where event_sequence in (102,103,104);
        update game_events set event_source='client' where event_sequence=106;
        insert into game_events overriding user value
            select * from game_events where event_sequence=103 on conflict (event_id) do nothing;
        call play(5,5,'game_over');
        call event_at(5,111,'buff_triggered','B07');
        call event_at(5,112,'synergy_triggered','S01');
        delete from game_events where run_id=md5('run5')::uuid and event_type='run_start';
    `)
    const usage=version(await query('27-actions.sql'))
    assert.deepEqual(usage.buff_usage,{
        B02:{acquired:0,triggered:1,consumed:0},B05:{acquired:1,triggered:1,consumed:1}
    })
    assert.deepEqual([usage.measured_buffs,+usage.granted_uses,+usage.consumed_uses],[1,5,2])
    assert.deepEqual(usage.synergy_contributions,{
        S05:{granted:1,consumed:1,probability_changes:1,combo_preserved:0,inherited:1},
        S06:{granted:0,consumed:0,probability_changes:0,combo_preserved:1,inherited:0}
    })
}
