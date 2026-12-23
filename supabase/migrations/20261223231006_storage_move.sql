-- STO-06. _run_request가 인증 세션, 회차 소유권, 버전과 재전송을 확인한다.
create function public._handle_move_storage_slot(p_player_id uuid, p_run_id uuid, p_payload jsonb)
returns jsonb language plpgsql set search_path = '' as $$
declare
  source_id uuid;
  target_id uuid;
  keys constant text[] := array['from_slot','to_slot','source_equipment_id','target_equipment_id'];
begin
  if jsonb_typeof(p_payload) is distinct from 'object' then
    raise exception 'INVALID_REQUEST';
  end if;
  if not (p_payload ?& keys) or p_payload - keys <> '{}'::jsonb
      or jsonb_typeof(p_payload->'from_slot') <> 'number' or p_payload->>'from_slot' !~ '^[0-4]$'
      or jsonb_typeof(p_payload->'to_slot') <> 'number' or p_payload->>'to_slot' !~ '^[0-4]$'
      or jsonb_typeof(p_payload->'source_equipment_id') <> 'string'
      or jsonb_typeof(p_payload->'target_equipment_id') not in ('string','null') then
    raise exception 'INVALID_REQUEST';
  end if;
  begin
    source_id := (p_payload->>'source_equipment_id')::uuid;
    target_id := (p_payload->>'target_equipment_id')::uuid;
  exception when invalid_text_representation then
    raise exception 'INVALID_REQUEST';
  end;
  return public._storage_move_slot(p_player_id, (p_payload->>'from_slot')::integer,
      (p_payload->>'to_slot')::integer, source_id, target_id);
end $$;

revoke all on function public._handle_move_storage_slot(uuid,uuid,jsonb) from public, anon, authenticated;
revoke all on function public._storage_move_slot(uuid,integer,integer,uuid,uuid) from public, anon, authenticated;

create function public.move_storage_slot(p_request_id uuid, p_run_id uuid, p_session_id uuid,
    p_expected_version bigint, p_payload jsonb)
returns jsonb language sql security definer set search_path = '' as $$
  select public._run_request('move_storage_slot', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;
revoke all on function public.move_storage_slot(uuid,uuid,uuid,bigint,jsonb) from public, anon, authenticated;
grant execute on function public.move_storage_slot(uuid,uuid,uuid,bigint,jsonb) to authenticated;
