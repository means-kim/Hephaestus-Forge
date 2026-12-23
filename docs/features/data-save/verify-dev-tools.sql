-- 로컬 PGlite 전용. Tools/CaseCheck/auth.sql과 전체 마이그레이션을 빈 DB에 먼저 실행한다.
begin;
do $$
begin
  if exists(select from auth.users) or not current_setting('plpgsql.check_asserts')::boolean then raise exception 'empty fixture required'; end if;
end $$;
select set_config('request.jwt.claims',jsonb_build_object('sub',gen_random_uuid(),
  'session_id',gen_random_uuid(),'role','authenticated')::text,true);
insert into auth.users values(auth.uid(),'fixture@example.invalid','{}');
insert into auth.sessions values((auth.jwt()->>'session_id')::uuid,auth.uid(),now(),now());
select public.initialize_player(gen_random_uuid());
update public.analytics_preferences set participation_status='accepted',selected_at=now(),notice_version='2026-12-23'
  where player_id=auth.uid();
select public.start_game(gen_random_uuid(),null,(auth.jwt()->>'session_id')::uuid,null,
  jsonb_build_object('execution_id',gen_random_uuid()));

do $$
declare
  u uuid:=auth.uid();
  sid uuid:=(auth.jwt()->>'session_id')::uuid;
  rid uuid;
  ver bigint;
  req uuid:=gen_random_uuid();
  p jsonb;
  response jsonb;
  grant_gold jsonb:='{"action":"gold","value":"123"}';
  start_gold bigint;
  fn regprocedure;
begin
  select run_id,save_version,current_gold into strict rid,ver,start_gold from public.game_saves where player_id=u;
  assert not has_function_privilege('anon','public.dev_tools(uuid,uuid,uuid,bigint,jsonb)','execute');
  assert has_function_privilege('authenticated','public.dev_tools(uuid,uuid,uuid,bigint,jsonb)','execute');
  for fn in select oid::regprocedure from pg_proc where proname in ('_dev_mark_run','_dev_buff','_handle_dev_tools') loop
    assert not has_function_privilege('authenticated',fn,'execute');
  end loop;
  foreach p in array array[grant_gold,'{"action":"save"}','{"action":"reset"}','{"action":"ending"}'] loop
    assert public.dev_tools(req,rid,sid,ver,p)->>'error_code'='ACCESS_DENIED';
  end loop;
  assert exists(select from public.game_events where run_id=rid and not is_test);
  update public.profiles set is_developer=true where player_id=u;
  assert public.dev_tools(req,rid,gen_random_uuid(),ver,grant_gold)->>'error_code'='INVALID_REQUEST';
  assert public.dev_tools(gen_random_uuid(),gen_random_uuid(),sid,ver,grant_gold)->>'error_code'='INVALID_GAME_STATE';
  assert public.dev_tools(gen_random_uuid(),rid,sid,ver+1,grant_gold)->>'error_code'='VERSION_CONFLICT';
  assert public.dev_tools(gen_random_uuid(),rid,sid,ver,grant_gold||'{"player_id":"other"}')->>'error_code'='INVALID_REQUEST';
  foreach p in array array['{"action":"gold","value":"-1"}'::jsonb,'{"action":"level","value":"100"}',
      '{"action":"buff","value":"B02:6"}','{"action":"synergy","value":"S00"}','{"action":"unknown"}'] loop
    assert public.dev_tools(gen_random_uuid(),rid,sid,ver,p)->>'error_code'='INVALID_REQUEST';
  end loop;
  foreach p in array array['{"action":"save"}'::jsonb,'{"action":"requests"}','{"action":"probability"}','{"action":"reset"}'] loop
    response:=public.dev_tools(gen_random_uuid(),rid,sid,ver,p);
    assert response->>'success'='true' and response#>'{result,data}' is not null;
  end loop;
  assert public.dev_tools(gen_random_uuid(),null,sid,null,'{"action":"reset"}')#>>'{result,data,open_reset_confirmation}'='true';
  assert public.dev_tools(gen_random_uuid(),rid,sid,ver,'{"action":"relic","value":"R99"}')->>'error_code'='INVALID_RELIC';
  assert public.dev_tools(gen_random_uuid(),rid,sid,ver,'{"action":"gold","value":true}')->>'error_code'='INVALID_REQUEST';
  assert not (select is_test from public.game_runs where run_id=rid);
  response:=public.dev_tools(req,rid,sid,ver,grant_gold);
  assert response->>'success'='true',response::text;
  assert public.dev_tools(req,rid,sid,ver,grant_gold)=response;
  assert (select current_gold=start_gold+123 and save_version=ver+1 from public.game_saves where run_id=rid);
  assert (select is_test from public.game_runs where run_id=rid);
  assert not exists(select from public.game_events where run_id=rid and not is_test);
  update public.profiles set is_developer=false where player_id=u;
  assert public.dev_tools(req,rid,sid,ver,grant_gold)->>'error_code'='ACCESS_DENIED';
  update public.profiles set is_developer=true where player_id=u;
  ver:=ver+1;
  foreach p in array array['{"action":"ether","value":"10"}'::jsonb,'{"action":"equipment","value":"EQ-004"}',
      '{"action":"buff","value":"B02:3"}','{"action":"buff","value":"B04:1"}',
      '{"action":"relic","value":"R01"}','{"action":"synergy","value":"S01"}',
      '{"action":"level","value":"35"}','{"action":"force","value":"success"}',
      '{"action":"destroy"}','{"action":"codex"}'] loop
    response:=public.dev_tools(gen_random_uuid(),rid,sid,ver,p);
    assert response->>'success'='true',p::text||response::text;
    ver:=ver+1;
    assert (response->>'save_version')::bigint=ver;
    case p->>'action'
      when 'equipment' then assert (select equipment_state->>'equipment_id'='EQ-004' from public.game_saves where run_id=rid);
      when 'synergy' then assert (public._synergy_active(u)->'active_ids') ? 'S01';
      when 'buff' then assert (select destruction_buffs @> jsonb_build_array(jsonb_build_object('buff_id',left(p->>'value',3))) from public.game_saves where run_id=rid);
      when 'force' then assert (select current_level=36 from public.game_saves where run_id=rid);
      when 'destroy' then assert (select current_level<36 from public.game_saves where run_id=rid);
      when 'codex' then assert (select is_codex_complete from public.player_progress where player_id=u);
      else null;
    end case;
  end loop;
  foreach p in array array['{"action":"force","value":"failure"}'::jsonb,'{"action":"force","value":"slip"}',
      '{"action":"force","value":"great_success"}','{"action":"force","value":"great_failure"}'] loop
    response:=public.dev_tools(gen_random_uuid(),rid,sid,ver,p);
    assert response#>>'{result,judgment,result}'=p->>'value',response::text;
    ver:=ver+1;
  end loop;
  begin
    response:=public.dev_tools(gen_random_uuid(),rid,sid,ver,'{"action":"game_over"}');
    assert response#>>'{result,run_result,status}'='game_over',response::text;
    raise exception 'undo game over';
  exception when raise_exception then
    if sqlerrm <> 'undo game over' then raise; end if;
  end;
  response:=public.dev_tools(gen_random_uuid(),rid,sid,ver,'{"action":"ending"}');
  assert response#>>'{result,run_result,ending_phase}'='birth',response::text;
  assert (select current_level=100 from public.game_saves where run_id=rid);
  assert public.dev_tools(gen_random_uuid(),rid,sid,ver+1,grant_gold)->>'error_code'='INVALID_GAME_STATE';
  assert not exists(select from public.game_events where run_id=rid and not is_test);
end $$;
set constraints all immediate;
rollback;