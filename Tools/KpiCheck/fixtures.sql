insert into game_versions(version_id, schema_version, description)
values ('qa', 1, 'fixture'), ('qa2', 1, 'fixture');
insert into balance_versions(balance_version_id, change_reason) values ('qa', 'fixture');
insert into auth.users(id) select md5('user' || n)::uuid from generate_series(1,20) n;
insert into profiles(player_id, login_id, analytics_player_id)
select md5('user' || n)::uuid, 'user' || n, md5('analysis' || n)::uuid from generate_series(1,20) n;

-- 시험 전용. 한 회차를 만들고 서버의 시작과 종료만 기록한다.
create procedure play(n int, who int, outcome text, minutes int default 10, active int default 5)
language plpgsql as $$
declare
    t timestamptz := timestamptz '2026-01-01 00:00Z' + n * interval '1 hour';
    rid uuid := md5('run' || n)::uuid;
    aid uuid := md5('analysis' || who)::uuid;
begin
    insert into game_runs(run_id,player_id,game_version_id,balance_version_id,test_round,test_group,
        status,started_at,ended_at,elapsed_ms,active_ms,initial_state)
    values (rid,md5('user' || who)::uuid,'qa','qa',1,'A',outcome,t,
        case when outcome <> 'in_progress' then t + minutes * interval '1 minute' end,
        minutes*60000,active*60000,'{}');
    insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
        occurred_at,event_type,system_type,elapsed_ms,active_ms)
    values (gen_random_uuid(),rid,aid,'server',1,t,'run_start','run',0,0);
    if outcome <> 'in_progress' then
        insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
            occurred_at,event_type,system_type,elapsed_ms,active_ms)
        values (gen_random_uuid(),rid,aid,'server',100,t + minutes * interval '1 minute',
            'run_end','run',minutes*60000,active*60000);
    end if;
end $$;

create procedure hit(n int, idx int, before_lv int, after_lv int, ms int)
language sql as $$
    insert into enhancement_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,
        occurred_at,elapsed_ms,active_ms,request_id,attempt_number,equipment_instance_id,equipment_id,
        initial_level,level_before,level_after,level_delta,gold_before,gold_after,base_cost,actual_cost,
        is_free,combo_before,combo_after,initial_result,final_result,highest_level,
        base_probabilities,final_probabilities)
    select gen_random_uuid(),run_id,analytics_player_id,'server',idx+1,occurred_at+ms*interval '1 ms',
        ms,0,gen_random_uuid(),idx,gen_random_uuid(),'qa',0,before_lv,after_lv,after_lv-before_lv,
        100,90,10,10,false,0,0,'success','success',after_lv,'{}','{}'
    from game_events where run_id=md5('run' || n)::uuid and event_type='run_start';
$$;

create procedure send_attempt(n int, req uuid, kind text, idx int, sent int, received int)
language sql as $$
    insert into network_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,
        occurred_at,request_id,request_type,attempt_index,sent_at,received_at,latency_ms,is_success,is_timeout)
    select gen_random_uuid(),run_id,analytics_player_id,'client',idx,occurred_at,req,kind,idx,
        occurred_at+sent*interval '1 ms',occurred_at+received*interval '1 ms',received-sent,
        received is not null,received is null
    from game_events where run_id=md5('run' || n)::uuid and event_type='run_start';
$$;

create procedure broken(n int, sec int, lv int, retry int, rec80 int, rec100 int)
language sql as $$
    insert into destruction_logs(event_id,run_id,analytics_player_id,event_source,event_sequence,
        occurred_at,elapsed_ms,active_ms,equipment_instance_id,destroyed_level,equipment_grade,
        highest_level,gold_at_destruction,ether_at_destruction,new_initial_level,first_retry_ms,
        recovery_50_ms,recovery_80_ms,recovery_100_ms,recovery_status)
    select gen_random_uuid(),run_id,analytics_player_id,'server',sec,occurred_at+sec*interval '1s',
        sec*1000,0,gen_random_uuid(),lv,'qa',lv,100,0,0,retry,rec80,rec80,rec100,'fixture'
    from game_events where run_id=md5('run' || n)::uuid and event_type='run_start';
$$;

create procedure event_at(n int, sec int, kind text, content text default null)
language sql as $$
    insert into game_events(event_id,run_id,analytics_player_id,event_source,event_sequence,
        occurred_at,elapsed_ms,active_ms,event_type,system_type,content_id)
    select gen_random_uuid(),run_id,analytics_player_id,
        case when kind in ('shop_open','tutorial_completed','tutorial_skip','mouse_enhance',
                           'keyboard_enhance','enhance_blocked') then 'client' else 'server' end,
        sec,occurred_at+sec*interval '1s',
        sec*1000,0,kind,'qa',content
    from game_events where run_id=md5('run' || n)::uuid and event_type='run_start';
$$;
