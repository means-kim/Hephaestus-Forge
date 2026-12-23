-- CORE-14. 임시 계정만 사용하고 마지막 예외로 모든 변경을 취소한다.
do $test$
declare
  u uuid:=gen_random_uuid(); s uuid:=gen_random_uuid(); r uuid;
  p jsonb:=jsonb_build_object('execution_id',gen_random_uuid()); req uuid;
  v jsonb; good public.game_saves; bad public.game_saves; b public.save_backups;
begin
  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Qa'||left(replace(u::text,'-',''),10));
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id) values(u);
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id) values(u);
  v:=public.start_game(gen_random_uuid(),null,s,null,p);
  if v->>'success' is distinct from 'true' then raise exception 'FAIL START %',v->>'error_code'; end if;
  p:=p||'{"mode":"sync"}';
  v:=public.load_game(gen_random_uuid(),null,s,null,p);
  if v->>'success' is distinct from 'true' or v#>>'{result,save_recovered}'='true' then raise exception 'FAIL SYNC'; end if;
  select * into strict good from public.game_saves where player_id=u;
  r:=good.run_id;
  select * into strict b from public.save_backups where player_id=u;
  update public.game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}' where player_id=u returning * into bad;
  v:=public.start_game(gen_random_uuid(),r,s,bad.save_version,p);
  if v#>>'{state_changes,save_recovery}' is distinct from 'reload_required' then raise exception 'FAIL REPLACE'; end if;
  v:=public.update_play_state(gen_random_uuid(),r,s,null,'{}');
  if v#>>'{state_changes,save_recovery}' is distinct from 'reload_required' then raise exception 'FAIL PERIODIC'; end if;
  if (select g from public.game_saves g where player_id=u) is distinct from bad then raise exception 'FAIL WROTE'; end if;

  -- 손상본을 절대 백업하지 않는다. 거절한 요청의 행도 새로 만들지 않는다.
  for i in 1..6 loop
    begin
      case i
        when 1 then delete from public.save_backups where player_id=u;
        when 2 then update public.save_backups set snapshot='{}' where player_id=u;
        when 3 then update public.save_backups set snapshot=snapshot||jsonb_build_object('player_id',gen_random_uuid()) where player_id=u;
        when 4 then update public.save_backups set snapshot=snapshot||jsonb_build_object('run_id',gen_random_uuid()) where player_id=u;
        when 5 then update public.save_backups set snapshot=snapshot||'{"current_gold":1}' where player_id=u;
        when 6 then update public.save_backups set save_version=good.save_version where player_id=u;
      end case;
      req:=gen_random_uuid();
      v:=public.load_game(req,null,s,null,p);
      if v->>'error_code' is distinct from 'SAVE_FAILED' or v#>>'{state_changes,save_recovery}' is distinct from 'unavailable'
        or (select g from public.game_saves g where player_id=u) is distinct from bad
        or exists(select from public.processed_requests where request_id=req) then raise exception 'FAIL BLOCK %',i; end if;
      raise exception 'UNDO';
    exception when raise_exception then if sqlerrm<>'UNDO' then raise; end if; end;
  end loop;
  req:=gen_random_uuid();
  v:=public.load_game(req,null,s,null,p);
  if v#>>'{result,save_recovered}' is distinct from 'true' or v->>'message' is null
    or (v->>'save_version')::bigint is distinct from good.save_version+1
    or v#>'{state_changes,active_equipment}' is distinct from good.equipment_state
    or public.load_game(req,null,s,null,p) is distinct from v
    or (select x from public.save_backups x where player_id=u) is distinct from b then raise exception 'FAIL RESTORE'; end if;
  -- 강화 직전의 정상 장비라도 이미 확정한 레벨과 영구 진행을 취소하면 안 된다.
  req:=gen_random_uuid();
  v:=public.enhance_equipment(req,r,s,good.save_version+1,
    jsonb_build_object('equipment_id',good.equipment_state->'instance_id','buff_timer',null));
  if v->>'success' is distinct from 'true' then raise exception 'FAIL HIT %',v->>'error_code'; end if;
  select * into strict b from public.save_backups where player_id=u;
  update public.game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}' where player_id=u returning * into bad;
  if public.load_game(gen_random_uuid(),null,s,null,p)#>>'{state_changes,save_recovery}' is distinct from 'unavailable'
    or (select x from public.save_backups x where player_id=u) is distinct from b
    or (select g from public.game_saves g where player_id=u) is distinct from bad
    or (select response_data from public.processed_requests where request_id=req) is distinct from v
    or public._enhance_is_first(u) then raise exception 'FAIL REWIND'; end if;
  if exists(select from pg_proc f where f.pronamespace='public'::regnamespace and left(proname,6)='_save_'
    and (has_function_privilege('anon',f.oid,'execute') or has_function_privilege('authenticated',f.oid,'execute')))
    then raise exception 'FAIL GRANTS'; end if;
  raise exception 'SAVE_RECOVERY_OK rollback';
end $test$;
