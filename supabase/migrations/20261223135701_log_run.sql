-- ANA-06~07. 출처별 순번을 구분한다. 취소된 거래의 순번은 비어도 된다.
create sequence public.analytics_server_sequence;
revoke all on sequence public.analytics_server_sequence from public, anon, authenticated;

create function public._log_context(u uuid, r uuid, req uuid, kind text) returns public.game_events
language plpgsql set search_path = '' as $$
declare c public.game_events;
begin
  select p.analytics_player_id into c.analytics_player_id
    from public.analytics_preferences x join public.profiles p using(player_id)
    where x.player_id=u and x.participation_status='accepted' and x.notice_version >= '2026-12-23'
    for share of x nowait;
  if not found then return null; end if;
  select g.run_id,g.elapsed_ms,g.active_ms,g.is_test into c.run_id,c.elapsed_ms,c.active_ms,c.is_test
    from public.game_runs g where g.player_id=u and g.run_id=r;
  if not found then return null; end if;
  c.request_id:=req;
  c.event_type:=kind;
  c.event_id:=gen_random_uuid();
  c.occurred_at:=now();
  return c;
end $$;

create function public._log_event(c public.game_events, sys text, kind text, data jsonb default '{}',
    content text default null, eid uuid default gen_random_uuid()) returns uuid
language plpgsql set search_path = '' as $$
begin
  insert into public.game_events(event_id,analytics_player_id,run_id,request_id,event_sequence,event_source,
      occurred_at,elapsed_ms,active_ms,is_test,system_type,event_type,content_id,event_data)
    values(eid,c.analytics_player_id,c.run_id,c.request_id,nextval('public.analytics_server_sequence'),'server',
      c.occurred_at,c.elapsed_ms,c.active_ms,c.is_test,sys,kind,content,data);
  return eid;
end $$;

-- 뒤의 세 마이그레이션은 해당 함수만 교체한다.
create function public._log_plan(kind text, b public.game_saves, payload jsonb)
returns jsonb language sql set search_path = '' as $$ select '{}'::jsonb $$;
create function public._log_book(kind text, u uuid)
returns jsonb language sql set search_path = '' as $$ select '{}'::jsonb $$;
revoke all on function public._log_plan(text,public.game_saves,jsonb) from public,anon,authenticated;
revoke all on function public._log_book(text,uuid) from public,anon,authenticated;

create function public._log_enhance(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
begin return; end $$;
create function public._log_economy(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
begin return; end $$;
create function public._log_content(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
begin return; end $$;

-- feat/pause에서 update_play_state의 저장 성공 직후, 같은 거래와 계정 잠금 안에서만 부른다.
create function public._log_suspend(u uuid, r uuid, req uuid, payload jsonb) returns void
language plpgsql set search_path = '' as $$
declare c public.game_events; g public.game_saves;
begin
  if payload->'suspend' is distinct from 'true'::jsonb or req is null then return; end if;
  c:=public._log_context(u,r,req,'run_suspend');
  if c.run_id is null then return; end if;
  select * into strict g from public.game_saves where player_id=u and run_id=r and ending_phase is null;
  if exists(select from public.game_events e where e.run_id=r and e.event_source='server'
      and e.event_type='run_suspend' and e.request_id=req) then return; end if;
  perform public._log_event(c,'game_flow','run_suspend',jsonb_build_object(
    'game_state',g.game_state,'level',g.current_level,'highest_level',g.highest_level));
  perform public._log_enhance(c,g,g,'{}','{}');
exception when others then null;
end $$;

create function public._log_interruption(c public.game_events, b public.game_saves) returns void
language plpgsql set search_path = '' as $$
declare last_kind text; t timestamptz; detected timestamptz:=c.occurred_at;
begin
  -- 한 실행의 끝을 한 번만 추정한다. 이전 참여 구간까지 거슬러 올라가지 않는다.
  select e.event_type into last_kind from public.game_events e
    where e.run_id=c.run_id and e.event_source='server'
      and e.event_type in ('run_start','run_resume','run_suspend','run_interrupted')
    order by e.event_sequence desc limit 1;
  if last_kind is null or last_kind not in ('run_start','run_resume') then return; end if;
  select q.processed_at into t from public.processed_requests q
    where q.player_id=b.player_id and q.run_id=c.run_id and q.request_id<>c.request_id
      and q.response_data->'success'='true' and q.request_type<>'check_recovery'
      and (q.request_type<>'load_game' or exists(select from public.game_events e
        where e.run_id=c.run_id and e.event_type='run_resume' and e.request_id=q.request_id))
    order by q.processed_at desc limit 1;
  if t is null or t<(select selected_at from public.analytics_preferences where player_id=b.player_id) then return; end if;
  c.occurred_at:=t;
  c.event_type:='run_interrupted';
  perform public._log_event(c,'game_flow','run_interrupted',
    jsonb_build_object('estimated',true,'last_activity_at',t,'detected_at',detected));
  perform public._log_enhance(c,b,b,'{}','{}');
end $$;

create function public._log_end(c public.game_events, r public.game_runs) returns void
language plpgsql set search_path = '' as $$
declare f jsonb:=r.final_state;
begin
  c.run_id:=r.run_id;
  c.is_test:=r.is_test;
  c.elapsed_ms:=r.elapsed_ms;
  c.active_ms:=r.active_ms;
  if r.status='abandoned' then
    perform public._log_event(c,'game_flow','run_abandon',jsonb_build_object(
      'level',f->'level','gold',f->'gold','ether',f->'ether'));
  elsif r.status='game_over' then
    perform public._log_event(c,'game_flow','run_game_over',jsonb_build_object('reason',r.end_reason,'recovery','exhausted'));
  elsif r.status='cleared' then
    perform public._log_event(c,'game_flow','run_clear',jsonb_build_object('clear_ms',r.clear_ms));
  end if;
  perform public._log_event(c,'game_flow','run_end',jsonb_build_object('reason',r.end_reason,
    'level',f->'level','highest_level',f->'highest_level','gold',f->'gold','ether',f->'ether',
    'statistics',r.run_statistics,'active_synergies',f->'active_synergies',
    'relics',(select jsonb_agg(x->'relic_id') from jsonb_array_elements(f->'relics') x)));
end $$;

create function public._log_action(u uuid, rid uuid, req uuid, kind text, payload jsonb, b public.game_saves, output jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  c public.game_events; old_c public.game_events; a public.game_saves; r public.game_runs;
  res jsonb:=output->'result'; changes jsonb:=output->'state_changes';
begin
  if kind in ('check_recovery','update_ending_phase') then return; end if;
  c:=public._log_context(u,rid,req,kind);
  if c.run_id is null then return; end if;
  -- 함수 사이에서만 쓴다. _log_event는 명시적으로 넘긴 필드만 기록한다.
  c.event_data:=output->'_prior';
  select * into strict a from public.game_saves where player_id=u and run_id=rid;
  if kind='load_game' then
    if b.ending_phase is not null then return; end if;
    if payload->>'mode' in ('check','resume') and b.play_state->>'execution_id'<>payload->>'execution_id' then
      perform public._log_interruption(c,b);
    end if;
    if payload->>'mode'<>'resume' and a.ending_phase is null then return; end if;
    if payload->>'mode'='resume' then
      perform public._log_event(c,'game_flow','run_resume',jsonb_build_object('resume_count',
        (select resume_count from public.game_runs where run_id=rid)));
    end if;
  elsif kind='start_game' then
    if b.run_id is not null and b.ending_phase is null then
      select * into strict r from public.game_runs where player_id=u and run_id=b.run_id and status='replaced';
      old_c:=c;
      old_c.run_id:=r.run_id;
      old_c.event_type:='replaced';
      perform public._log_enhance(old_c,b,b,'{}','{}');
      perform public._log_end(c,r);
    elsif b.ending_phase='result' then
      perform public._log_event(c,'game_flow','run_restarted',jsonb_build_object('previous_run_id',b.run_id));
    end if;
    perform public._log_event(c,'game_flow','run_start',jsonb_build_object('gold',a.current_gold,'ether',a.current_ether,
      'codex_growth',(select initial_state->'codex_growth' from public.game_runs where run_id=rid)),null,c.event_id);
  end if;

  perform public._log_enhance(c,b,a,res,changes);
  perform public._log_content(c,b,a,res,changes);
  perform public._log_economy(c,b,a,res,changes);
  if a.ending_phase is not null and (b.ending_phase is null or b.run_id<>rid) then
    select * into strict r from public.game_runs where run_id=rid;
    perform public._log_end(c,r);
  end if;
end $$;

revoke all on function public._log_context(uuid, uuid, uuid, text) from public, anon, authenticated;
revoke all on function public._log_event(public.game_events, text, text, jsonb, text, uuid) from public, anon, authenticated;
revoke all on function public._log_enhance(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
revoke all on function public._log_economy(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
revoke all on function public._log_content(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
revoke all on function public._log_suspend(uuid, uuid, uuid, jsonb) from public, anon, authenticated;
revoke all on function public._log_interruption(public.game_events, public.game_saves) from public, anon, authenticated;
revoke all on function public._log_end(public.game_events, public.game_runs) from public, anon, authenticated;
revoke all on function public._log_action(uuid, uuid, uuid, text, jsonb, public.game_saves, jsonb) from public, anon, authenticated;

-- 20261223030100과 동일하며 7단계만 추가한다.
create or replace function public._run_request(
  p_type text, p_requires_run boolean,
  p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb
) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_fingerprint text;
  v_previous public.processed_requests;
  v_before public.game_saves;
  v_prior jsonb;
  v_code text;
  v_reason text;
  v_hint text;
  v_detail text;
  v_state jsonb := '{}';
  v_output jsonb;
  v_response jsonb;
  v_version bigint;
  v_run_id uuid;
begin
  -- 1. 계정별로 요청을 줄 세운다. 기다리는 동안 세션이 바뀔 수 있어 잠근 뒤에 검사한다.
  perform 1 from public.profiles p where p.player_id = v_player_id for update;
  v_code := public._session_error(p_session_id);
  if v_code is null and num_nulls(p_request_id, p_payload) > 0 then
    v_code := 'INVALID_REQUEST';
  end if;
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  -- 2. 같은 요청이면 버전을 비교하기 전에 확정된 응답을 돌려준다.
  -- 재로그인 뒤의 재전송도 같은 요청이므로 세션 ID는 지문에 넣지 않는다.
  v_fingerprint := encode(sha256(convert_to(
    jsonb_build_array(p_type, p_run_id, p_expected_version, p_payload)::text, 'utf8')), 'hex');
  select * into v_previous from public.processed_requests r where r.request_id = p_request_id;
  if found then
    if v_previous.player_id = v_player_id and v_previous.request_fingerprint = v_fingerprint then
      return v_previous.response_data;
    end if;
    return public._error_response(p_request_id, 'REQUEST_CONFLICT', null);
  end if;

  -- 3. 현재 저장을 잠그고 회차와 버전을 확인한다.
  select * into v_before from public.game_saves g where g.player_id = v_player_id for update;
  if p_run_id is null then
    if p_requires_run then
      v_code := 'INVALID_REQUEST';
    end if;
  elsif p_expected_version is null then
    v_code := 'INVALID_REQUEST';
  elsif v_before.run_id is distinct from p_run_id then
    v_code := 'INVALID_GAME_STATE';
  elsif v_before.save_version <> p_expected_version then
    v_code := 'VERSION_CONFLICT';
  elsif not exists (select 1 from public.game_runs r where r.run_id = p_run_id and r.status = 'in_progress') then
    v_code := 'INVALID_GAME_STATE';
  end if;

  -- 4. 기능의 처리 함수를 실행한다. 거절하면 이 블록에서 바꾼 것만 되돌아간다.
  if v_code is null then
    -- 응답에서 사라지는 판정 직전 값만 메모리에 보관한다. 선택 변경 중에는 건너뛴다.
    begin
      if exists(select from public.analytics_preferences where player_id=v_player_id and participation_status='accepted'
          and notice_version>='2026-12-23') then
        v_prior:=public._log_plan(p_type,v_before,p_payload) || public._log_book(p_type,v_player_id);
      end if;
    exception when others then v_prior:=null;
    end;
    begin
      execute format('select public.%I($1, $2, $3)', '_handle_' || p_type)
        into v_output using v_player_id, p_run_id, p_payload;
      v_output := public._flow_after_request(p_type, v_player_id, p_payload, v_output);
    exception when sqlstate 'P0001' then
      get stacked diagnostics v_reason = message_text, v_hint = pg_exception_hint, v_detail = pg_exception_detail;
      v_code := case when public._error_message(v_reason) is not null then v_reason else v_hint end;
      -- 공개 코드로 바꿀 수 없으면 예상하지 못한 오류다. 거래 전체를 취소한다.
      if public._error_message(v_code) is null then
        raise;
      end if;
      v_state := coalesce(nullif(v_detail, '')::jsonb, '{}');
    end;
  end if;

  -- 5. 성공이면 직전 상태를 백업하고 버전을 올린다. 회차가 바뀌어도 버전은 계속 커진다.
  if v_code is null then
    update public.game_saves g set save_version = coalesce(v_before.save_version, 0) + 1
      where g.player_id = v_player_id
      returning g.save_version, g.run_id into v_version, v_run_id;
    -- 다른 회차의 상태는 복구에 쓸 수 없으므로 같은 회차일 때만 백업한다.
    if v_before.run_id = v_run_id then
      insert into public.save_backups (player_id, run_id, save_version, snapshot)
        values (v_player_id, v_run_id, v_before.save_version, to_jsonb(v_before))
        on conflict (player_id) do update set run_id = excluded.run_id, save_version = excluded.save_version,
          snapshot = excluded.snapshot, created_at = now();
    end if;
    v_response := jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
      'result', coalesce(v_output -> 'result', '{}'), 'state_changes', coalesce(v_output -> 'state_changes', '{}'),
      'error_code', null, 'message', null);
  else
    v_run_id := v_before.run_id;
    v_version := v_before.save_version;
    v_response := public._error_response(p_request_id, v_code, v_version, v_state);
  end if;

  -- 6. 변경과 확정 응답을 같은 거래에 남긴다.
  insert into public.processed_requests (request_id, player_id, run_id, request_type, request_fingerprint, response_data, save_version)
    values (p_request_id, v_player_id, v_run_id, p_type, v_fingerprint, v_response, v_version);
  update public.active_sessions a set last_active_at = now() where a.player_id = v_player_id;
  -- 7. 새로 확정한 행동만 전달한다. 참여 검사와 분석 오류는 게임 거래 밖으로 전파하지 않는다.
  if v_code is null and v_run_id is not null and v_prior is not null then
    begin
      perform public._log_action(v_player_id, v_run_id, p_request_id, p_type, p_payload, v_before,
        v_output || jsonb_build_object('_prior',v_prior));
    exception when others then null;
    end;
  end if;
  return v_response;
end $$;
