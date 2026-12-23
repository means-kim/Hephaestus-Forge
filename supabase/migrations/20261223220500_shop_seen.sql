-- SHP-07: 상점에서 확인한 상품의 NEW 해제를 주기 저장으로 받는다.
--
--   update_play_state에 {"shop": {"seen_version": 화면에 표시한 상품 버전}}을 더한다. 생략할 수 있다.
--   회차는 요청의 run_id로 확인한다. 그 사이 상품이 바뀌었으면 오류 없이 무시해 새 상품의 NEW와 함께 보낸 시간 저장을 지킨다.
--   다른 항목처럼 저장 버전은 비교하거나 올리지 않는다.

create function public._play_save_shop(p_user uuid, p_run_id uuid, p_shop jsonb) returns void
language plpgsql set search_path = '' as $$
begin
  -- 소수를 버리면 확인하지 않은 버전이 될 수 있어 정수만 받는다.
  if (jsonb_typeof(p_shop -> 'seen_version') = 'number' and p_shop ->> 'seen_version' ~ '^[0-9]{1,15}$') is not true then
    raise exception 'INVALID_REQUEST';
  end if;
  perform public._shop_mark_seen(p_user, p_run_id, (p_shop ->> 'seen_version')::bigint);
end $$;

revoke all on function public._play_save_shop(uuid, uuid, jsonb) from public, anon, authenticated;

-- 20261223160000_tutorial_history.sql의 본문에 shop만 더했다. 서명과 실행 권한은 그대로다.
create or replace function public._handle_update_play_state(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
begin
  perform 1 from public.game_saves g where g.player_id = p_player_id for update;
  -- 이미 끝났거나 교체된 회차의 늦은 저장은 받지 않는다.
  if public._run_assert_in_progress(p_player_id) is distinct from p_run_id then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if nullif(p_payload -> 'play_time', 'null') is not null then
    perform public._play_save_time(p_player_id, p_run_id, p_payload -> 'play_time');
  end if;
  if nullif(p_payload -> 'buff_timer', 'null') is not null then
    perform public._play_save_buff_timer(p_player_id, p_payload -> 'buff_timer');
  end if;
  if nullif(p_payload -> 'codex', 'null') is not null then
    perform public._play_save_codex(p_player_id, p_payload -> 'codex');
  end if;
  if nullif(p_payload -> 'tutorial', 'null') is not null then
    perform public._save_tutorial(p_player_id, p_payload -> 'tutorial');
  end if;
  if nullif(p_payload -> 'shop', 'null') is not null then
    perform public._play_save_shop(p_player_id, p_run_id, p_payload -> 'shop');
  end if;
  return '{}';
end $$;
