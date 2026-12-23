module.exports = async ({ db, query, assert }) => {
    await db.exec(`
        call play(1,1,'cleared');
        call play(2,2,'game_over');
        call hit(1,1,20,0,10000);
        call hit(1,2,20,21,20000);
        call hit(1,3,0,1,30000);
        call hit(1,4,1,2,40000);
        call hit(1,5,2,4,50000);
        call hit(1,6,99,100,60000);
        call hit(1,7,4,5,70000);
        call hit(2,8,4,5,10000);
        update game_runs set is_test=true where run_id=md5('run2')::uuid;
        update enhancement_logs set
            request_id=md5('hit' || attempt_number)::uuid,
            is_tutorial=attempt_number=3,is_final=attempt_number=6,
            input_interval_ms=case when attempt_number=1 then 180 else 220 end,
            final_probabilities='{"great_success":0,"success":0.8,"failure":0,"slip":0,"great_failure":0,"destroy":0.2}';
        update enhancement_logs set initial_result='destroy',final_result='protected',destruction_protected=true
            where attempt_number=1;
        update enhancement_logs set final_probabilities=final_probabilities ||
            case attempt_number when 2 then '{"destroy":0.6,"success":0.4}'::jsonb
                when 4 then '{"destroy":0,"success":0.9,"great_success":0.1}'::jsonb
                when 5 then '{"destroy":0,"success":0,"great_success":1}'::jsonb
                when 7 then '{"success":"bad"}'::jsonb end
            where attempt_number in (2,4,5,7);
        call send_attempt(1,md5('hit1')::uuid,'enhance_equipment',1,0,null);
        call send_attempt(1,md5('hit1')::uuid,'enhance_equipment',2,1900,2000);
        call send_attempt(1,md5('hit2')::uuid,'enhance_equipment',1,0,100);
        call send_attempt(1,md5('hit6')::uuid,'enhance_final',1,0,null);
    `)
    const rows = (await query('26-probability.sql')).filter(r => r.result === 'destroy')
    assert.equal(rows.length, 6)
    const row = rows.find(r => !r.is_final && !r.is_tutorial && r.distribution === 'regular')
    // 파괴 기대 0.2+0.6=0.8, 최초 1/2, 방어 후 0/2, 차이 +10%p.
    assert.deepEqual([row.attempts,+row.expected,row.actual,row.after_protection,+row.difference_pp,
        row.linked_requests,+row.sends,row.below_200ms,+row.mean_input_ms],[2,0.8,1,0,10,2,3,1,200])
    assert.equal(rows.find(r => r.distribution === 'invalid').expected,null)
    assert.deepEqual([+row.initial_pct,+row.final_pct],[50,0])
    for (const kind of ['great_100','success_100']) assert.equal(rows.find(r => r.distribution===kind).attempts,1)
    assert.equal(rows.find(r => r.is_tutorial).attempts,1)
    assert.equal(rows.find(r => r.is_final).attempts,1)
    const net = await query('26-network.sql')
    const normal = net.find(r => r.request_type === 'enhance_equipment')
    // 100, 2000ms의 평균·중앙값 1050, 선형 보간 P95 1905.
    assert.deepEqual([normal.requests,+normal.retries,normal.responses,+normal.mean_ms,normal.median_ms,
        normal.p95_ms,+normal.timeout_request_pct],[2,1,2,1050,1050,1905,50])
    assert(Math.abs(+normal.timeout_send_pct-100/3)<1e-8)
    assert.equal(net.find(r => r.request_type === 'enhance_final').mean_ms,null)
    await db.exec(`
        call event_at(1,1,'mouse_enhance');
        call event_at(1,2,'keyboard_enhance');
        update game_events set event_data='{"interval_ms":300}',request_id=md5('hit1')::uuid
            where event_type in ('mouse_enhance','keyboard_enhance');
        update enhancement_logs set input_interval_ms=null where attempt_number=1;
    `)
    const ambiguous=(await query('26-probability.sql')).find(r=>!r.is_final && !r.is_tutorial
        && r.distribution==='regular' && r.result==='destroy')
    assert.deepEqual([ambiguous.attempts,ambiguous.input_samples,+ambiguous.mean_input_ms],[2,1,220])
}
