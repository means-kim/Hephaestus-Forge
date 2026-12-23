-- ANA-31. 빈 로컬 PGlite 전용. 실서버 실행 금지. 마지막 예외로 모든 변경을 취소한다.
do $test$
declare
  u uuid := gen_random_uuid(); s uuid := gen_random_uuid(); a uuid; r uuid;
  ex jsonb := jsonb_build_object('execution_id',gen_random_uuid()); v jsonb;
  saved public.game_saves; backup public.save_backups; stat public.player_statistics;
  progress public.player_progress; pref public.analytics_preferences; run public.game_runs;
  overlap_at timestamptz := '2000-01-01 15:00+00'; unique_at timestamptz := '2000-01-01 06:00+00';
  expires timestamptz := '2000-02-01 00:00+00'; t text; n bigint;
begin
  if exists(select from public.analytics_test_periods) or exists(select from public.game_runs) then
    raise exception 'EMPTY_PGLITE_ONLY';
  end if;
  foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs',
    'game_events','network_logs','error_logs'] loop
    execute format('select count(*) from public.%I', t) into n;
    if n<>0 then raise exception 'EMPTY_PGLITE_ONLY'; end if;
  end loop;
  if has_table_privilege('authenticated','public.analytics_test_periods','insert')
    or has_table_privilege('anon','public.analytics_retention_counts','select')
    or exists (select from pg_proc where pronamespace='public'::regnamespace
      and proname in ('_purge_expired_analytics','_log_retention_round','_sync_retention_round')
      and (has_function_privilege('anon',oid,'execute') or has_function_privilege('authenticated',oid,'execute')
        or not coalesce(proconfig @> array['search_path=""'],false))) then raise exception 'FAIL ACL'; end if;
  begin
    perform public._purge_expired_analytics(now()+interval '1 day');
    raise exception 'FAIL FUTURE';
  exception when raise_exception then if sqlerrm <> 'INVALID_RETENTION_TIME' then raise; end if;
  end;
  insert into public.analytics_test_periods values
    (1,'2000-01-01 00:00+00','2000-01-02 00:00+00'),
    (2,'2000-01-01 12:00+00','2000-01-20 00:00+00'),
    (3,'2000-01-01 18:00+00',null);

  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Qa'||left(replace(u::text,'-',''),10))
    returning analytics_player_id into a;
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id) values(u);
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id) values(u);
  perform public.start_game(gen_random_uuid(),null,s,null,ex);
  perform public.load_game(gen_random_uuid(),null,s,null,ex||'{"mode":"sync"}');
  select * into strict saved from public.game_saves where player_id=u;
  select * into strict backup from public.save_backups where player_id=u;
  r := saved.run_id;
  update public.analytics_preferences set participation_status='accepted', notice_version='2026-12-23', selected_at=now()
    where player_id=u;
  -- 원본 7종은 겹치는 시간대에 발생했지만 명시된 회차가 우선한다. 첫 행은 나중에 번호를 지정한다.
  insert into public.game_events(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,event_type,system_type)
    values(gen_random_uuid(),a,r,1,'server',overlap_at,'run_start','run');
  update public.game_runs set test_round=1 where run_id=r returning * into run;
  insert into public.enhancement_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,elapsed_ms,active_ms,
    request_id,attempt_number,equipment_instance_id,equipment_id,initial_level,level_before,level_after,level_delta,
    gold_before,gold_after,base_cost,actual_cost,is_free,combo_before,combo_after,initial_result,final_result,highest_level,
    base_probabilities,final_probabilities)
    values(gen_random_uuid(),a,r,2,'server',overlap_at,0,0,gen_random_uuid(),1,gen_random_uuid(),'EQ-001',0,0,1,1,
      1000,1000,10,0,true,0,0,'success','success',1,'{}','{}');
  insert into public.sale_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,elapsed_ms,active_ms,
    equipment_instance_id,equipment_id,sale_level,equipment_grade,initial_level,equipment_attempts,equipment_total_cost,
    base_price,final_price,ether_earned,gold_before,gold_after,sale_source,is_auto,is_batch,has_reward)
    values(gen_random_uuid(),a,r,3,'server',overlap_at,0,0,gen_random_uuid(),'EQ-001',1,'common',0,1,0,
      10,10,0,1000,1010,'manual',false,false,true);
  insert into public.currency_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,elapsed_ms,active_ms,
    source_event_id,currency_type,change_type,amount_before,delta_amount,amount_after,source_system)
    values(gen_random_uuid(),a,r,4,'server',overlap_at,0,0,gen_random_uuid(),'gold','sale',1000,10,1010,'sale');
  insert into public.destruction_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,elapsed_ms,active_ms,
    equipment_instance_id,destroyed_level,equipment_grade,highest_level,gold_at_destruction,ether_at_destruction,new_initial_level,recovery_status)
    values(gen_random_uuid(),a,r,5,'server',overlap_at,0,0,gen_random_uuid(),10,'common',10,1010,0,0,'pending');
  insert into public.network_logs(event_id,analytics_player_id,run_id,event_source,occurred_at,request_id,request_type,attempt_index,sent_at,is_success)
    values(gen_random_uuid(),a,r,'client',overlap_at,gen_random_uuid(),'load_game',1,overlap_at,true);
  insert into public.error_logs(event_id,analytics_player_id,run_id,event_source,occurred_at,system_type,error_type)
    values(gen_random_uuid(),a,r,'client',overlap_at,'run','linked');
  -- 각각 유일, 중복, 미등록, 종료 미정, 종료 경계 중복. 첫 번째만 삭제한다.
  insert into public.error_logs(event_id,event_source,occurred_at,system_type,error_type) values
    (gen_random_uuid(),'client',unique_at,'run','unique'),
    (gen_random_uuid(),'client',overlap_at,'run','overlap'),
    (gen_random_uuid(),'client','1999-12-01 00:00+00','run','unknown'),
    (gen_random_uuid(),'client','2000-01-25 00:00+00','run','open'),
    (gen_random_uuid(),'client','2000-01-02 00:00+00','run','edge');
  -- 다른 테스트와 일정이 없는 명시 번호는 발생 시각이 1번 기간이라도 대상에서 제외한다.
  for i in 2..3 loop
    insert into public.game_runs(player_id,game_version_id,balance_version_id,test_round,status,ended_at,initial_state)
      values(u,run.game_version_id,run.balance_version_id,case when i=2 then 2 else 99 end,'abandoned',now(),'{}')
      returning run_id into r;
    insert into public.error_logs(event_id,analytics_player_id,run_id,event_source,occurred_at,system_type,error_type)
      values(gen_random_uuid(),a,r,'client',unique_at,'run','other'||i);
  end loop;
  update public.analytics_preferences set participation_status='declined' where player_id=u returning * into pref;
  select * into strict stat from public.player_statistics where player_id=u;
  select * into strict progress from public.player_progress where player_id=u;
  if public._purge_expired_analytics(expires-interval '1 microsecond')<>0 then raise exception 'FAIL EARLY'; end if;
  begin
    v := public.reset_game_data(gen_random_uuid(),saved.run_id,s,saved.save_version,'{"confirm":true}');
    if v#>>'{result,reset}' is distinct from 'true' or (select count(*) from public.error_logs)<>8
      then raise exception 'FAIL RESET'; end if;
    if public._purge_expired_analytics(expires)<>8 then raise exception 'FAIL RESET RETENTION'; end if;
    raise exception 'UNDO';
  exception when raise_exception then if sqlerrm <> 'UNDO' then raise; end if;
  end;
  if exists(select from public.analytics_retention_counts) then raise exception 'FAIL UNDO'; end if;
  if public._purge_expired_analytics(expires)<>8 then raise exception 'FAIL EXPIRE'; end if;
  if public._purge_expired_analytics(expires)<>0 then raise exception 'FAIL REPEAT'; end if;
  if (select count(*) from public.analytics_retention_counts where test_round=1)<>7
    or (select sum(deleted_count) from public.analytics_retention_counts)<>8
    or (select array_agg(error_type order by error_type) from public.error_logs)
      is distinct from array['edge','open','other2','other3','overlap','unknown']
    then raise exception 'FAIL SCOPE'; end if;
  if (select g from public.game_saves g where player_id=u) is distinct from saved
    or (select b from public.save_backups b where player_id=u) is distinct from backup
    or (select g from public.game_runs g where run_id=saved.run_id) is distinct from run
    or (select p from public.player_progress p where player_id=u) is distinct from progress
    or (select x from public.player_statistics x where player_id=u) is distinct from stat
    or (select x from public.analytics_preferences x where player_id=u) is distinct from pref
    then raise exception 'FAIL REQUIRED DATA'; end if;
  -- 재참여해도 기존 일정을 유지한다. 두 기간이 모두 만료돼도 중복 건은 보류한다.
  update public.analytics_preferences set participation_status='accepted' where player_id=u;
  n := public._purge_expired_analytics();
  if n<>1 or exists(select from public.error_logs where error_type='other2')
    or not exists(select from public.error_logs where error_type='overlap') then raise exception 'FAIL LATER %',n; end if;
  raise exception 'RETENTION_OK rollback';
end $test$;
