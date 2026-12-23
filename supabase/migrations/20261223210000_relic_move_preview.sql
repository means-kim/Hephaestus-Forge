-- R15 인접 배율을 다시 계산한 다음 같은 응답에서 강화 화면도 갱신한다.
create or replace function public._handle_move_relic(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  src jsonb := p_payload->'from_slot';
  dst jsonb := p_payload->'to_slot';
  items jsonb;
  swapped boolean;
begin
  if (jsonb_typeof(src) = 'number' and src::text ~ '^[0-4]$' and
      jsonb_typeof(dst) = 'number' and dst::text ~ '^[0-4]$' and src <> dst) is not true then
    raise exception using errcode = 'P0001', message = 'INVALID_REQUEST';
  end if;
  select relic_state into items from public.game_saves
    where player_id = p_player_id and run_id = p_run_id and ending_phase is null for update;
  if not found then raise exception using errcode = 'P0001', message = 'INVALID_GAME_STATE'; end if;
  if not exists (select from jsonb_array_elements(items) x where x->'slot_index' = src) then
    raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
  end if;
  swapped := exists (select from jsonb_array_elements(items) x where x->'slot_index' = dst);
  perform public._relic_store(p_player_id, (select jsonb_agg(jsonb_set(x, '{slot_index}',
    case x->'slot_index' when src then dst when dst then src else x->'slot_index' end))
    from jsonb_array_elements(items) x));
  perform public._relic_recalculate(p_player_id);
  return jsonb_build_object('result', jsonb_build_object('from_slot', src, 'to_slot', dst, 'is_swapped', swapped),
    'state_changes', jsonb_build_object('relics', public._relic_snapshot(p_player_id),
      'enhance', public._enhance_state(p_player_id)));
end $$;
