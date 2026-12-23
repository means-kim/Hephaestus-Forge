-- 실제 서버 검증(PR #40)에서 찾은 강화 간격 오판과 회생 판정의 부하를 고친다.

-- 정상 간격의 입력을 막지 않는다. 나머지는 20261222202100_enhance_transactions.sql과 같다.
create or replace function public._enhance_check(p_save public.game_saves, p_payload jsonb, p_is_final boolean) returns void
language plpgsql set search_path = '' as $$
declare
  v_id uuid := (public._sell_read_ids(jsonb_build_array(p_payload -> 'equipment_id')))[1];
  v_level integer := p_save.equipment_state ->> 'current_level';
  v_paused_id uuid := p_save.play_state ->> 'paused_equipment_id';
begin
  if p_save.ending_phase is not null then
    raise exception using errcode = 'P0001', message = 'INVALID_GAME_STATE';
  end if;
  if v_level is null then
    raise exception using errcode = 'P0001', message = 'NO_ACTIVE_EQUIPMENT', hint = 'INVALID_EQUIPMENT';
  end if;
  if (p_save.equipment_state ->> 'instance_id')::uuid <> v_id then
    raise exception using errcode = 'P0001', message = 'NOT_ACTIVE_EQUIPMENT', hint = 'INVALID_EQUIPMENT';
  end if;
  if v_level = 100 then
    raise exception using errcode = 'P0001', message = 'MAX_LEVEL_REACHED', hint = 'INVALID_GAME_STATE';
  end if;
  if p_is_final then
    -- 시도 ID의 모양을 검사한다.
    perform public._sell_read_ids(jsonb_build_array(p_payload -> 'attempt_id'));
    if (v_level = 99 and v_paused_id = v_id) is not true then
      raise exception using errcode = 'P0001', message = 'NOT_READY_FOR_FINAL', hint = 'INVALID_GAME_STATE';
    end if;
  elsif v_level = 99 or v_paused_id = v_id then
    raise exception using errcode = 'P0001', message = 'ENHANCE_PAUSED', hint = 'INVALID_GAME_STATE';
  end if;
  -- 정상 화면은 0.2초 간격을 지킨다. 앞 요청이 늦게 도착하면 한 번의 간격은 얼마든지 짧아지므로 최근 5회의 평균이 절반보다 짧을 때만 막는다.
  if (select count(*) from public.processed_requests q where q.player_id = p_save.player_id and q.processed_at > now() - interval '0.5 seconds'
      and q.request_type in ('enhance_equipment', 'enhance_final') and (q.response_data ->> 'success')::boolean) >= 5 then
    raise exception using errcode = 'P0001', message = 'ENHANCE_COOLDOWN';
  end if;
end $$;

-- 바로 강화할 수 있으면 다시 계산하지 않는다. 나머지는 20261223030100_flow_requests.sql과 같다.
create or replace function public._flow_after_request(p_type text, p_user uuid, p_payload jsonb, p_output jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid;
  v_flow jsonb;
  v_output jsonb := p_output;
  v_preview constant jsonb := p_output #> '{state_changes,enhance,preview}';
begin
  if p_type not in ('start_game', 'load_game', 'enhance_equipment', 'enhance_final', 'sell_equipment', 'sell_equipment_batch', 'store_equipment', 'swap_equipment',
      'purchase_relic', 'refresh_shop', 'toggle_shop_lock', 'move_relic') then
    return p_output;
  end if;
  if p_type = 'load_game' and p_payload ->> 'mode' = 'check' then
    return p_output;
  end if;
  select r.run_id into v_run_id from public.game_saves g join public.game_runs r on r.run_id = g.run_id where g.player_id = p_user and r.status = 'in_progress';
  -- 이번 요청에서 클리어했다.
  if v_run_id is null then
    return p_output;
  end if;
  -- 강화는 모든 처리가 끝난 상태로 미리보기를 만든다. 0.2초마다 오는 요청이므로 같은 결론이면 그 값을 쓴다.
  if p_type in ('enhance_equipment', 'enhance_final') and (v_preview ->> 'is_affordable')::boolean then
    return jsonb_set(p_output, '{state_changes,flow}', jsonb_build_object('status', 'ready', 'gold', p_output #> '{state_changes,currency,gold}',
      'cost', v_preview -> 'cost', 'shortage', greatest(0, (v_preview ->> 'cost')::bigint - (p_output #>> '{state_changes,currency,gold}')::bigint),
      'is_chance', false, 'first_action', null));
  end if;
  v_flow := public._flow_evaluate(p_user);
  if v_flow ->> 'status' = 'exhausted' then
    if nullif(p_payload -> 'play_time', 'null') is not null then
      perform public._play_save_time(p_user, v_run_id, p_payload -> 'play_time');
    end if;
    perform public._run_finish(p_user, 'game_over');
    v_output := jsonb_build_object('result', (v_output -> 'result') || jsonb_build_object('run_result', public._run_report(p_user)),
      'state_changes', (v_output -> 'state_changes') || jsonb_build_object('synergy', public._synergy_active(p_user),
        'buffs', public._buff_snapshot(p_user), 'enhance', public._enhance_state(p_user)));
  end if;
  return jsonb_set(v_output, '{state_changes,flow}', v_flow);
end $$;
