-- 회차에 고정된 버전의 규칙만 사용한다.
create function public._relic_rules(p_user uuid, p_content text) returns setof jsonb
language sql stable set search_path = '' as $$
  select b.rule_data from public.game_saves s
    join public.game_runs r using (player_id, run_id)
    join public.balance_rules b using (balance_version_id)
    where s.player_id = p_user and b.system_type = 'relic' and b.content_id = p_content
    order by b.rule_level;
$$;
revoke all on function public._relic_rules(uuid, text) from public, anon, authenticated;

create function public._relic_store(p_user uuid, p_items jsonb) returns void
language plpgsql set search_path = '' as $$
begin
  if p_items is null or jsonb_typeof(p_items) <> 'array' then
    raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
  end if;
  if not (select count(*) = count(distinct x->>'slot_index')
             and count(*) = count(distinct x->>'relic_id')
             and count(*) = count(distinct x->>'instance_id')
             and count(*) = count(*) filter (where jsonb_typeof(x->'slot_index') = 'number'
               and x->>'slot_index' ~ '^[0-4]$'
               and x->>'relic_id' in (select d->>'relic_id' from public._relic_rules(p_user, 'relics') d))
           from jsonb_array_elements(p_items) x) then
    raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
  end if;
  update public.game_saves set relic_state = (select coalesce(jsonb_agg(x order by x->>'slot_index'), '[]')
    from jsonb_array_elements(p_items) x) where player_id = p_user;
  if not found then raise exception using errcode = 'P0001', message = 'INVALID_GAME_STATE'; end if;
end $$;
revoke all on function public._relic_store(uuid, jsonb) from public, anon, authenticated;

create function public._relic_reset_run(p_user uuid) returns void
language sql set search_path = '' as $$
  select public._relic_store(p_user, '[]');
$$;
revoke all on function public._relic_reset_run(uuid) from public, anon, authenticated;

create function public._relic_amplify_multipliers(p_user uuid) returns table(slot_index int, multiplier numeric)
language sql stable set search_path = '' as $$
  with slots as (
    select (x->>'slot_index')::int pos, x->>'relic_id' id
    from public.game_saves s, jsonb_array_elements(s.relic_state) x where s.player_id = p_user
  ), sources as (
    select pos, (e->>'value')::numeric bonus from slots
    join public._relic_rules(p_user, 'relic_effects') e on e->>'relic_id' = id
    where e->>'effect_type' = 'adjacent_amplification'
  )
  select a.pos, case when exists (select from sources where pos = a.pos) then 1
    else least((c->>'max_amplify_multiplier')::numeric,
      1 + coalesce((select sum(bonus) from sources where abs(pos - a.pos) = 1), 0)) end
  from slots a, public._relic_rules(p_user, 'relic_config') c;
$$;
revoke all on function public._relic_amplify_multipliers(uuid) from public, anon, authenticated;

-- 수치 보정은 여기서 한 번만 한다. 성장 단위, 콤보 조건, 계약 하락률은 고정이다.
create function public._relic_effects(p_user uuid)
returns table(item jsonb, effect jsonb, mult numeric, val numeric, qty numeric, period int, capacity int)
language sql stable set search_path = '' as $$
  with active as (
    select x, e, case when (e->>'is_amplifiable')::boolean then a.multiplier else 1 end m
    from public.game_saves s cross join lateral jsonb_array_elements(s.relic_state) x
    join public._relic_amplify_multipliers(p_user) a on a.slot_index = (x->>'slot_index')::int
    join public._relic_rules(p_user, 'relic_effects') e on e->>'relic_id' = x->>'relic_id'
    where s.player_id = p_user
  )
  select x, e, m,
    (e->>'value')::numeric * case when e->>'effect_type' = 'break_replacement' then 1 else m end,
    case when e->>'effect_type' = 'sale_extra_chance' then (e->>'amount')::numeric * m
         else round((e->>'amount')::numeric * m) end,
    case when x->>'relic_id' in ('R12','R18','R19') and e->>'interval' is not null
      then greatest(1, round((e->>'interval')::numeric / m)::int) else (e->>'interval')::int end,
    case when e->>'initial' is not null then round((e->>'cap')::numeric * m)::int end
  from active;
$$;
revoke all on function public._relic_effects(uuid) from public, anon, authenticated;

create function public._relic_snapshot(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  select coalesce(jsonb_agg(item || jsonb_build_object('multiplier', mult,
    'max_uses', case when item->>'relic_id' in ('R08','R11') then qty end,
    'max_charges', capacity, 'interval', period) order by item->>'slot_index'), '[]')
  from public._relic_effects(p_user) where effect->>'effect_index' = '1';
$$;
revoke all on function public._relic_snapshot(uuid) from public, anon, authenticated;

create function public._relic_recalculate(p_user uuid) returns void
language sql set search_path = '' as $$
  select public._relic_store(p_user, coalesce(jsonb_agg(case when capacity is not null
    then item || jsonb_build_object('current_charges', least(capacity, (item->>'current_charges')::int))
    else item end), '[]'))
  from public._relic_effects(p_user) where effect->>'effect_index' = '1';
$$;
revoke all on function public._relic_recalculate(uuid) from public, anon, authenticated;

create function public._relic_equip(p_user uuid, p_relic_id text, p_slot_index int, p_price int) returns jsonb
language plpgsql set search_path = '' as $$
declare
  items jsonb;
  equipped jsonb;
  slot int := p_slot_index;
  charges int;
begin
  select relic_state into items from public.game_saves where player_id = p_user for update;
  if slot is null then
    select min(i) into slot from generate_series(0,4) i
      where not items @> jsonb_build_array(jsonb_build_object('slot_index', i));
  end if;
  if slot is null or p_price is null or p_price < 0 then
    raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
  end if;
  equipped := jsonb_build_object('instance_id', gen_random_uuid(), 'slot_index', slot, 'relic_id', p_relic_id,
    'purchase_price', p_price, 'consumed_uses', 0, 'current_charges', 0, 'trigger_progress', 0,
    'growth_count', 0, 'free_stock', 0, 'free_stock_order', null, 'acquired_at', now());
  perform public._relic_store(p_user, items || equipped);
  select least(capacity, round((effect->>'initial')::numeric * mult)::int) into charges
    from public._relic_effects(p_user) where item->>'relic_id' = p_relic_id and capacity is not null;
  if charges is not null then
    equipped := equipped || jsonb_build_object('current_charges', charges);
    perform public._relic_store(p_user, items || equipped);
  end if;
  perform public._relic_recalculate(p_user);
  return equipped;
end $$;
revoke all on function public._relic_equip(uuid, text, int, int) from public, anon, authenticated;

create function public._relic_refund_amount(p_user uuid, p_slot_index int) returns int
language sql stable set search_path = '' as $$
  select coalesce((select floor((item->>'purchase_price')::numeric * (c->>'refund_rate')::numeric *
    case when item->>'relic_id' in ('R08','R11') then
      greatest(0, (effect->>'amount')::int - (item->>'consumed_uses')::int) else 1 end /
    case when item->>'relic_id' in ('R08','R11') then (effect->>'amount')::int else 1 end)::int
    from public._relic_effects(p_user), public._relic_rules(p_user, 'relic_config') c
    where (item->>'slot_index')::int = p_slot_index and effect->>'effect_index' = '1'), 0);
$$;
revoke all on function public._relic_refund_amount(uuid, int) from public, anon, authenticated;

create function public._relic_remove(p_user uuid, p_slot_index int, p_reason text) returns jsonb
language plpgsql set search_path = '' as $$
declare
  items jsonb;
  removed jsonb;
begin
  select relic_state into items from public.game_saves where player_id = p_user for update;
  select x into removed from jsonb_array_elements(items) x where (x->>'slot_index')::int = p_slot_index;
  if removed is null then raise exception using errcode = 'P0001', message = 'INVALID_RELIC'; end if;
  perform public._relic_store(p_user, (select coalesce(jsonb_agg(x), '[]')
    from jsonb_array_elements(items) x where x <> removed));
  if p_reason <> 'replace' then perform public._relic_recalculate(p_user); end if;
  return removed || jsonb_build_object('reason', p_reason);
end $$;
revoke all on function public._relic_remove(uuid, int, text) from public, anon, authenticated;

create function public._handle_move_relic(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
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
    'state_changes', jsonb_build_object('relics', public._relic_snapshot(p_player_id)));
end $$;
revoke all on function public._handle_move_relic(uuid, uuid, jsonb) from public, anon, authenticated;

create function public.move_relic(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb)
returns jsonb language sql security definer set search_path = '' as $$
  select public._run_request('move_relic', true, p_request_id, p_run_id, p_session_id, p_expected_version, p_payload);
$$;
revoke all on function public.move_relic(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.move_relic(uuid, uuid, uuid, bigint, jsonb) to authenticated;
