-- 임시 계정과 실제 공개 RPC를 사용한다. 성공 표식도 예외로 발생시켜 전체 시험을 롤백한다.
do $test$
declare
  u uuid := gen_random_uuid(); s uuid := gen_random_uuid(); r uuid; req uuid;
  other_user uuid := gen_random_uuid(); other_session uuid := gen_random_uuid();
  a uuid; b uuid; ver bigint; i int; p jsonb; bad jsonb; v jsonb; prior jsonb; backup jsonb;
  before_save public.game_saves; after_save public.game_saves;
  fn oid;
begin
  foreach fn in array array[
      'public._handle_move_storage_slot(uuid,uuid,jsonb)'::regprocedure::oid,
      'public._storage_move_slot(uuid,integer,integer,uuid,uuid)'::regprocedure::oid,
      'public.move_storage_slot(uuid,uuid,uuid,bigint,jsonb)'::regprocedure::oid] loop
    if has_function_privilege('anon',fn,'execute')
       or has_function_privilege('authenticated',fn,'execute') is distinct from
         (fn='public.move_storage_slot(uuid,uuid,uuid,bigint,jsonb)'::regprocedure::oid)
       or not exists(select from pg_proc where oid=fn and 'search_path=""'=any(proconfig)) then
      raise exception 'MOVE_PRIVILEGES %',fn::regprocedure;
    end if;
  end loop;

  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Sto'||left(replace(u::text,'-',''),10));
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id) values(u);
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id) values(u);
  v := public.start_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',gen_random_uuid()));
  select run_id into strict r from public.game_saves where player_id=u;
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;
  for i in 0..1 loop
    update public.game_saves set current_level=20,highest_level=20,
      equipment_state=equipment_state||'{"current_level":20,"highest_level":20,"equipment_id":"EQ-005"}'
      where player_id=u returning save_version,equipment_state->>'instance_id' into ver,a;
    v := public.store_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('slot_index',i,'equipment_id',a));
    if v->>'success' is distinct from 'true' then raise exception 'MOVE_SETUP %',v; end if;
  end loop;
  update public.game_saves set current_combo=3 where player_id=u returning * into before_save;
  ver := before_save.save_version;
  a := public._storage_slot_id(before_save,0);
  b := public._storage_slot_id(before_save,1);
  p := jsonb_build_object('from_slot',0,'to_slot',4,'source_equipment_id',a,'target_equipment_id',null);
  select to_jsonb(t) into backup from public.save_backups t where player_id=u;

  foreach bad in array array[p||'{"to_slot":0}',p||'{"from_slot":-1}',p||'{"to_slot":5}',
      p||'{"to_slot":1.5}',p||'{"from_slot":"0"}',p-'target_equipment_id',
      p||'{"source_equipment_id":"invalid"}',p||'{"source_equipment_id":null}',p||'{"extra":1}'] loop
    v := public.move_storage_slot(gen_random_uuid(),r,s,ver,bad);
    if v->>'error_code' is distinct from 'INVALID_REQUEST' then raise exception 'MOVE_INVALID %',v; end if;
  end loop;
  foreach bad in array array[p||'{"from_slot":2}', p||jsonb_build_object('source_equipment_id',b),
      p||'{"to_slot":1}', p||jsonb_build_object('target_equipment_id',b)] loop
    v := public.move_storage_slot(gen_random_uuid(),r,s,ver,bad);
    if v->>'error_code' is distinct from 'INVALID_EQUIPMENT' then raise exception 'MOVE_CHANGED %',v; end if;
  end loop;
  v := public.move_storage_slot(gen_random_uuid(),gen_random_uuid(),s,ver,p);
  if v->>'error_code' is distinct from 'INVALID_GAME_STATE' then raise exception 'MOVE_RUN %',v; end if;
  v := public.move_storage_slot(gen_random_uuid(),r,gen_random_uuid(),ver,p);
  if v->>'success' is distinct from 'false' then raise exception 'MOVE_SESSION %',v; end if;
  v := public.move_storage_slot(gen_random_uuid(),r,s,ver-1,p);
  if v->>'error_code' is distinct from 'VERSION_CONFLICT' then raise exception 'MOVE_VERSION %',v; end if;
  if public._storage_lock(u) is distinct from before_save or
      (select to_jsonb(t) from public.save_backups t where player_id=u) is distinct from backup then
    raise exception 'MOVE_REJECT_WRITE';
  end if;

  insert into auth.users(id,email) values(other_user,other_user::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(other_session,other_user,now());
  insert into public.profiles(player_id,login_id) values(other_user,'Sto'||left(replace(other_user::text,'-',''),10));
  insert into public.active_sessions(player_id,session_id) values(other_user,other_session);
  perform set_config('request.jwt.claims',jsonb_build_object('sub',other_user,'session_id',other_session,'role','authenticated')::text,true);
  set local role authenticated;
  v := public.move_storage_slot(gen_random_uuid(),r,other_session,ver,p);
  if v->>'error_code' is distinct from 'INVALID_GAME_STATE' then raise exception 'MOVE_OWNER %',v; end if;
  reset role;
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  if public._storage_lock(u) is distinct from before_save then raise exception 'MOVE_OWNER_WRITE'; end if;

  set local role authenticated;
  req := gen_random_uuid();
  prior := public.move_storage_slot(req,r,s,ver,p);
  if prior#>>'{result,action}' is distinct from 'move' or prior#>>'{result,is_combo_reset}' is distinct from 'false'
      or prior#>>'{state_changes,storage,4,instance_id}' is distinct from a::text
      or prior#>'{state_changes,storage,0}' is distinct from 'null'::jsonb then raise exception 'MOVE_EMPTY %',prior; end if;
  v := public.move_storage_slot(req,r,s,ver,p||'{"to_slot":3}');
  if v->>'error_code' is distinct from 'REQUEST_CONFLICT' then raise exception 'MOVE_CONFLICT'; end if;
  v := public.move_storage_slot(gen_random_uuid(),r,s,ver+1,
    p||jsonb_build_object('from_slot',4,'to_slot',1,'target_equipment_id',b));
  if v#>>'{state_changes,storage,1,instance_id}' is distinct from a::text
      or v#>>'{state_changes,storage,4,instance_id}' is distinct from b::text then raise exception 'MOVE_SWAP %',v; end if;
  if public.move_storage_slot(req,r,s,ver,p) is distinct from prior then raise exception 'MOVE_REPLAY'; end if;
  reset role;
  after_save := public._storage_lock(u);
  if after_save.save_version<>ver+2 or after_save.current_combo<>3
      or after_save.equipment_state is distinct from before_save.equipment_state
      or after_save.current_gold<>before_save.current_gold or after_save.current_ether<>before_save.current_ether
      or public._equipment_snapshot(u) is distinct from v->'state_changes' then raise exception 'MOVE_STATE'; end if;
  raise exception 'STORAGE_MOVE_OK';
end $test$;
