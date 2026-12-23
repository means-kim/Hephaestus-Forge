-- CORE-14 / Q17. 백업은 직전 상태 한 건만 둔다. 최신 거래의 결과와 같은 상태인지 별도로 확인한다.
alter table public.save_backups add column confirmed_hash bytea;

create function public._save_hash(g public.game_saves) returns bytea
language sql stable strict set search_path = '' as $$
  select sha256(convert_to((to_jsonb(g)-'updated_at'-'save_version')::text,'UTF8'));
$$;

-- 현재 행과 백업에 같은 검사를 적용한다. 형식 오류는 손상으로 처리하고 DB 장애는 전파한다.
create function public._save_valid(g public.game_saves) returns boolean
language plpgsql stable set search_path = '' as $$
declare
  ver text;
  status text;
  item jsonb;
  catalog text[];
begin
  select r.balance_version_id,r.status into ver,status from public.game_runs r
    join public.game_versions v on v.version_id=r.game_version_id
    where r.player_id=g.player_id and r.run_id=g.run_id and v.schema_version=g.schema_version;
  if not found or (g.game_state='playing' and g.save_version>=1 and g.current_gold between 0 and 99999999999
      and g.current_ether between 0 and 999 and g.current_level between 0 and 100
      and g.highest_level between g.current_level and 100 and g.current_combo>=0 and g.forge_stage between 1 and 8
      and jsonb_typeof(g.play_state)='object' and (g.play_state->>'execution_id')::uuid is not null
      and jsonb_typeof(g.inventory_state)='array' and jsonb_typeof(g.relic_state)='array'
      and jsonb_typeof(g.destruction_buffs)='array' and jsonb_typeof(g.pending_effects)='array'
      and jsonb_typeof(g.shop_state->'products')='array'
      and (g.shop_state->>'shop_version')::bigint>0
      and (g.shop_state->>'free_refresh_remaining')::int between 0 and (g.shop_state->>'free_refresh_granted_max')::int
      and (g.shop_state->>'free_refresh_granted_max')::int between 0 and 2
      and (g.shop_state->>'refresh_count')::bigint>=0 and (g.shop_state->>'purchase_count')::bigint>=0
      and (g.shop_state->>'spent_ether')::bigint>=0 and jsonb_typeof(g.shop_state->'has_new')='boolean'
      and case status when 'in_progress' then g.ending_phase is null and g.current_level<100
        when 'cleared' then g.current_level=100 and g.ending_phase in ('birth','ending','credits','result','confirmed')
        else g.ending_phase in ('result','confirmed') end) is not true then return false; end if;

  if g.equipment_state ? 'slot_index' or (g.equipment_state->'current_level') is distinct from to_jsonb(g.current_level)
    then return false; end if;
  for item in select value from jsonb_array_elements(g.inventory_state||jsonb_build_array(g.equipment_state)) loop
    if public._equipment_object_error(item) is not null or jsonb_typeof(item->'current_level') is distinct from 'number'
      or not exists(select from public.balance_rules b where b.balance_version_id=ver and b.system_type='equipment'
        and b.content_id='equipment_definitions' and b.rule_level=(item->>'current_level')::int/5
        and b.rule_data->>'equipment_id'=item->>'equipment_id') then return false; end if;
  end loop;
  if exists(select from jsonb_array_elements(g.inventory_state) x having count(*)>5
      or count(*)<>count(distinct (x->>'slot_index')::int) or count(*)<>count(distinct (x->>'stored_order')::int)
      or count(*)<>count(distinct (x->>'instance_id')::uuid)
      or count(*)<>count(*) filter(where x->>'slot_index' ~ '^[0-4]$' and (x->>'stored_order')::int>=0
        and x->>'current_level'<>'100' and (x->>'instance_id')::uuid<>(g.equipment_state->>'instance_id')::uuid))
    then return false; end if;

  select array_agg(b.rule_data->>'relic_id') into catalog from public.balance_rules b
    where b.balance_version_id=ver and b.system_type='relic' and b.content_id='relics';
  if exists(select from jsonb_array_elements(g.relic_state) x having count(*)>5
      or count(*)<>count(distinct x->>'slot_index') or count(*)<>count(distinct x->>'relic_id')
      or count(*)<>count(distinct (x->>'instance_id')::uuid)
      or count(*)<>count(*) filter(where x->>'slot_index' ~ '^[0-4]$' and x->>'relic_id'=any(catalog)))
    then return false; end if;
  if exists(select from jsonb_array_elements(g.shop_state->'products') with ordinality a(x,n)
      having count(*)<>3 or count(distinct x->>'relic_id')<>3 or count(*) filter(where x @> '{"is_locked":true}')>1
      or count(*) filter(where x->'slot_index'=to_jsonb(n-1) and x->>'relic_id'=any(catalog)
        and jsonb_typeof(x->'is_locked')='boolean' and jsonb_typeof(x->'is_purchased')='boolean'
        and not x @> '{"is_locked":true,"is_purchased":true}')<>3) then return false; end if;
  if exists(select from jsonb_array_elements(g.destruction_buffs) x where (x->>'buff_id' ~ '^B0[1-8]$'
      and (x->>'level')::int between 1 and 5 and (x->>'instance_id')::uuid is not null) is not true)
    or exists(select from jsonb_array_elements(g.pending_effects) x where (x->>'effect_id' ~ '^SB0[1-4]$') is not true)
    then return false; end if;
  return true;
exception when data_exception then return false;
end $$;

create function public._save_failure(req uuid, ver bigint, reason text) returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object('success',false,'request_id',req,'save_version',ver,'result',null,
    'state_changes',jsonb_build_object('save_recovery',reason),'error_code','SAVE_FAILED',
    'message',case when reason='reload_required' then '저장 데이터를 다시 불러와 주세요.'
      else '저장 데이터를 복구할 수 없어 진행을 중단했습니다. 저장은 초기화되지 않았습니다.' end);
$$;

-- 호출자는 계정과 현재 저장을 잠갔다. 확정된 거래를 취소할 백업은 복구에 쓰지 않는다.
create function public._save_restore(g public.game_saves) returns boolean
language plpgsql set search_path = '' as $$
declare
  b public.save_backups;
  prior public.game_saves;
begin
  select * into b from public.save_backups where player_id=g.player_id and run_id=g.run_id
    and save_version=g.save_version-1 for update;
  if not found then return false; end if;
  prior:=jsonb_populate_record(null::public.game_saves,b.snapshot);
  if prior.player_id is distinct from g.player_id or prior.run_id is distinct from g.run_id
    or prior.save_version is distinct from b.save_version or prior.updated_at is null
    or not public._save_valid(prior) then return false; end if;
  if exists(select from public.processed_requests q where q.player_id=g.player_id and q.save_version>g.save_version)
    then return false; end if;
  if b.confirmed_hash is null then
    -- 도입 전 백업은 장비 종류 하나만 손상되고 그 외 모든 게임 값이 동일할 때만 사용한다.
    if (to_jsonb(g)-'save_version'-'updated_at')#-'{equipment_state,equipment_id}' is distinct from
       (to_jsonb(prior)-'save_version'-'updated_at')#-'{equipment_state,equipment_id}' then return false; end if;
  elsif public._save_hash(prior)<>b.confirmed_hash then
    return false;
  end if;
  update public.game_saves set schema_version=prior.schema_version,game_state=prior.game_state,
    current_gold=prior.current_gold,current_ether=prior.current_ether,current_level=prior.current_level,
    highest_level=prior.highest_level,current_combo=prior.current_combo,forge_stage=prior.forge_stage,
    equipment_state=prior.equipment_state,inventory_state=prior.inventory_state,relic_state=prior.relic_state,
    destruction_buffs=prior.destruction_buffs,pending_effects=prior.pending_effects,shop_state=prior.shop_state,
    play_state=prior.play_state,ending_phase=prior.ending_phase
    where player_id=g.player_id and run_id=g.run_id and save_version=g.save_version;
  return found;
exception when data_exception or check_violation then return false;
end $$;

revoke all on function public._save_hash(public.game_saves), public._save_valid(public.game_saves),
  public._save_failure(uuid,bigint,text), public._save_restore(public.game_saves) from public,anon,authenticated;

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
  v_recovered boolean := false;
  v_after public.game_saves;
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
    begin
      if v_before.player_id is not null and not public._save_valid(v_before) then
        if p_type<>'load_game' then
          return public._save_failure(p_request_id,v_before.save_version,'reload_required');
        end if;
        if not public._save_restore(v_before) then
          return public._save_failure(p_request_id,v_before.save_version,'unavailable');
        end if;
        v_recovered:=true;
        select * into strict v_before from public.game_saves where player_id=v_player_id;
      end if;
      -- 응답에서 사라지는 판정 직전 값만 메모리에 보관한다. 선택 변경 중에는 건너뛴다.
      begin
        if exists(select from public.analytics_preferences where player_id=v_player_id and participation_status='accepted'
            and notice_version>='2026-12-23') then
          v_prior:=public._log_plan(p_type,v_before,p_payload) || public._log_book(p_type,v_player_id);
        end if;
      exception when others then v_prior:=null;
      end;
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
      if v_recovered then
        return public._error_response(p_request_id,v_code,v_before.save_version);
      end if;
      v_state := coalesce(nullif(v_detail, '')::jsonb, '{}');
    end;
  end if;

  -- 5. 성공이면 직전 상태를 백업하고 버전을 올린다. 회차가 바뀌어도 버전은 계속 커진다.
  if v_code is null then
    update public.game_saves g set save_version = coalesce(v_before.save_version, 0) + 1
      where g.player_id = v_player_id
      returning g.* into v_after;
    v_version:=v_after.save_version;
    v_run_id:=v_after.run_id;
    -- 다른 회차의 상태는 복구에 쓸 수 없으므로 같은 회차일 때만 백업한다.
    if not v_recovered and v_before.run_id = v_run_id then
      insert into public.save_backups (player_id, run_id, save_version, snapshot, confirmed_hash)
        values (v_player_id, v_run_id, v_before.save_version, to_jsonb(v_before), public._save_hash(v_after))
        on conflict (player_id) do update set run_id = excluded.run_id, save_version = excluded.save_version,
          snapshot = excluded.snapshot, confirmed_hash=excluded.confirmed_hash, created_at = now();
    end if;
    v_response := jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
      'result', coalesce(v_output -> 'result', '{}'), 'state_changes', coalesce(v_output -> 'state_changes', '{}'),
      'error_code', null, 'message', null);
  else
    v_run_id := v_before.run_id;
    v_version := v_before.save_version;
    v_response := public._error_response(p_request_id, v_code, v_version, v_state);
  end if;

  if v_recovered then
    v_response:=jsonb_set(v_response,'{result,save_recovered}','true') ||
      jsonb_build_object('message','직전 정상 백업으로 저장 데이터를 복구했습니다.');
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

create or replace function public.update_play_state(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  v_code text;
  v_version bigint;
  v_before public.game_saves;
begin
  perform 1 from public.profiles p where p.player_id = v_player_id for update;
  v_code := public._session_error(p_session_id);
  if v_code is not null then
    return public._error_response(p_request_id, v_code, null);
  end if;

  select * into v_before from public.game_saves where player_id=v_player_id for update;
  if found and not public._save_valid(v_before) then
    return public._save_failure(p_request_id,v_before.save_version,'reload_required');
  end if;
  begin
    if num_nulls(p_request_id, p_run_id, p_payload) > 0 then
      raise exception 'INVALID_REQUEST';
    end if;
    perform public._handle_update_play_state(v_player_id, p_run_id, p_payload);
  exception when sqlstate 'P0001' then
    v_code := sqlerrm;
    -- 공개 코드가 아니면 예상하지 못한 오류다.
    if public._error_message(v_code) is null then
      raise;
    end if;
  end;

  select g.save_version into v_version from public.game_saves g where g.player_id = v_player_id;
  update public.active_sessions a set last_active_at = now() where a.player_id = v_player_id;
  if v_code is not null then
    return public._error_response(p_request_id, v_code, v_version);
  end if;
  -- 버전을 올리지 않는 B02 시간·읽음 저장도 직전 백업으로 되돌리면 안 된다.
  update public.save_backups b set confirmed_hash=public._save_hash(g)
    from public.game_saves g where g.player_id=v_player_id and b.player_id=g.player_id and b.run_id=g.run_id
      and (g.destruction_buffs,g.shop_state,g.play_state) is distinct from
          (v_before.destruction_buffs,v_before.shop_state,v_before.play_state);
  -- 중단 표시는 저장 성공 뒤에만 본다. 요청 ID는 내부 저장 함수에 전달되지 않는다.
  if p_payload -> 'suspend' = 'true'::jsonb then
    perform public._log_suspend(v_player_id, p_run_id, p_request_id, p_payload);
  end if;
  return jsonb_build_object('success', true, 'request_id', p_request_id, 'save_version', v_version,
    'result', '{}'::jsonb, 'state_changes', '{}'::jsonb, 'error_code', null, 'message', null);
end $$;

revoke all on function public._run_request(text,boolean,uuid,uuid,uuid,bigint,jsonb) from public,anon,authenticated;
revoke all on function public.update_play_state(uuid,uuid,uuid,bigint,jsonb) from public,anon;
grant execute on function public.update_play_state(uuid,uuid,uuid,bigint,jsonb) to authenticated;
