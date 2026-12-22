-- 강화·판매가 확률 재분배, 최종 상한과 보상 조건을 적용한다.
create function public._relic_modifiers(p_user uuid, p_context text, p_combo int default 0) returns jsonb
language plpgsql stable set search_path = '' as $$
declare
  out_data jsonb;
  r record;
  k text;
  v numeric;
  id text;
  applied jsonb := '[]';
  free jsonb := '[]';
begin
  if p_context = 'equipment_create' then return '{"initial_level_bonus":0}'; end if;
  if p_context = 'sell' then
    out_data := '{"sale_bonuses":[],"extra_chances":[],"extra_ether":0,"consumable_sales":[]}';
  elsif p_context in ('enhance','final_enhance') then
    out_data := '{"success_add":0,"great_success_add":0,"slip_reductions":[],"great_fail_reductions":[],
      "break_reductions":[],"break_add":0,"cost_reductions":[],"cost_increases":[],"additional_level":0}';
  else
    raise exception using errcode = 'P0001', message = 'INVALID_REQUEST';
  end if;

  for r in select * from public._relic_effects(p_user)
    where p_context <> 'final_enhance' or (effect->>'applies_final')::boolean
    order by item->>'slot_index', effect->>'effect_index'
  loop
    id := r.item->>'relic_id';
    k := r.effect->>'effect_type';
    v := r.val;
    if p_context = 'sell' then
      case k
        when 'sale_bonus' then k := 'sale_bonuses';
        when 'extra_ether' then v := round(v);
        when 'sale_extra_chance' then
          out_data := jsonb_set(out_data, '{extra_chances}', (out_data->'extra_chances') ||
            jsonb_build_object('relic_id', id, 'chance', least(1,v), 'amount', r.qty));
          continue;
        else continue;
      end case;
    else
      case k
        when 'success_rate' then k := 'success_add';
        when 'great_success_rate' then k := 'great_success_add';
        when 'growth_on_fail', 'growth_on_break' then
          v := least((r.effect->>'cap')::numeric * r.mult, v * ((r.item->>'growth_count')::int / r.period));
          k := case when id = 'R07' then 'success_add' else 'great_success_add' end;
        when 'combo_great_success' then
          v := least((r.effect->>'cap')::numeric * r.mult, v * greatest(0,p_combo));
          k := 'great_success_add';
        when 'combo_additional_level', 'additional_level' then
          if p_combo < (r.effect->>'threshold')::int then continue; end if;
          v := round(v);
          k := 'additional_level';
        when 'break_rate_add' then k := 'break_add';
        when 'slip_reduction','great_fail_reduction','break_reduction','cost_reduction','cost_increase' then
          k := k || 's';
        when 'periodic_free_enhance' then
          if (r.item->>'free_stock')::int > 0 then free := jsonb_build_array(id) || free; end if;
          continue;
        when 'emergency_free_enhance' then
          if (r.item->>'consumed_uses')::int < r.qty then free := free || jsonb_build_array(id); end if;
          continue;
        else continue;
      end case;
    end if;
    if v = 0 then continue; end if;
    if jsonb_typeof(out_data->k) = 'array' then
      out_data := jsonb_set(out_data, array[k], (out_data->k) || to_jsonb(v));
    else
      out_data := jsonb_set(out_data, array[k], to_jsonb((out_data->>k)::numeric + v));
    end if;
    if not applied @> jsonb_build_array(jsonb_build_object('relic_id', id)) then
      applied := applied || jsonb_build_object('relic_id', id, 'slot_index', r.item->'slot_index', 'multiplier', r.mult);
    end if;
  end loop;
  if p_context = 'sell' then return out_data; end if;
  return out_data || jsonb_build_object('applied', applied, 'free_sources', free);
end $$;
revoke all on function public._relic_modifiers(uuid, text, int) from public, anon, authenticated;

-- S04가 없을 때만 강화가 drop을 요청한다. 실패 후 안전 구간과 B08은 강화 담당이다.
create function public._relic_protect(p_user uuid, p_kind text, p_equipment_id uuid, p_level int, p_is_final boolean)
returns jsonb language plpgsql set search_path = '' as $$
declare
  r record;
  kind text;
begin
  for r in select * from public._relic_effects(p_user)
    where not p_is_final or (effect->>'applies_final')::boolean order by item->>'slot_index'
  loop
    if p_kind = 'break' then
      if r.item->>'relic_id' = 'R11' and (r.item->>'consumed_uses')::int < r.qty then
        kind := 'full';
      elsif r.item->>'relic_id' = 'R18' and (r.item->>'current_charges')::int > 0 then
        kind := 'full';
      end if;
      -- EQ-01~03 전에는 장비 이력을 검증할 수 없으므로 R19를 선택하지 않는다.
    elsif p_kind = 'drop' and r.item->>'relic_id' = 'R16' then
      if random() < least((r.effect->>'cap')::numeric, r.val) then kind := 'drop_nullify'; end if;
    end if;
    if kind is not null then
      return jsonb_build_object('protected', true, 'relic_id', r.item->>'relic_id',
        'slot_index', r.item->'slot_index', 'type', kind, 'drop_level', 0);
    end if;
  end loop;
  return '{"protected":false,"relic_id":null,"slot_index":null,"type":null,"drop_level":0}';
end $$;
revoke all on function public._relic_protect(uuid, text, uuid, int, boolean) from public, anon, authenticated;

-- 시너지 commit 이후, 행동 시작 때의 배율과 보호 판정으로 한 번만 정산한다.
create function public._relic_after_action(p_user uuid, p_context text, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  r record;
  x jsonb;
  id text;
  tag jsonb;
  items jsonb := '[]';
  changed jsonb := '[]';
  removed jsonb := '[]';
  events jsonb := '[]';
  final_action boolean := coalesce((p_payload->>'is_final')::boolean,false);
  source text := p_payload->>'free_source';
  paid boolean := (p_payload->>'paid_gold')::bigint > 0 and source is null;
  protected_id text := case when (p_payload#>>'{protection,protected}')::boolean
    then p_payload#>>'{protection,relic_id}' end;
  spend boolean := not coalesce((p_payload->>'preserve_protection')::boolean,false);
  progress int;
  stock int;
  charges int;
  uses int;
  growth int;
  next_order bigint;
begin
  if p_context = 'sell' then return '{"changed":[],"removed":[],"events":[]}'; end if;
  if p_context is distinct from 'enhance' or protected_id = 'R19' then
    raise exception using errcode = 'P0001', message = 'INVALID_REQUEST';
  end if;
  perform 1 from public.game_saves where player_id = p_user for update;
  for r in select * from public._relic_effects(p_user)
    where effect->>'effect_index' = '1' order by item->>'slot_index'
  loop
    x := r.item;
    id := x->>'relic_id';
    tag := jsonb_build_object('relic_id', id, 'slot_index', x->'slot_index');
    progress := (x->>'trigger_progress')::int;
    stock := (x->>'free_stock')::int;
    charges := (x->>'current_charges')::int;
    uses := (x->>'consumed_uses')::int;
    growth := (x->>'growth_count')::int;

    if protected_id = id then events := events || (tag || '{"type":"protect"}'::jsonb); end if;
    if not final_action and source = id and id in ('R08','R12') then
      events := events || (tag || '{"type":"free_enhance"}'::jsonb);
    end if;
    if (id = 'R07' and p_payload->>'result' in ('failure','slip','great_failure')
        and not coalesce((p_payload->>'drop_prevented')::boolean,false))
       or (id = 'R14' and (p_payload->>'is_real_break')::boolean) then
      if growth < r.period * (r.effect->>'cap')::numeric / (r.effect->>'value')::numeric then
        x := x || jsonb_build_object('growth_count', growth + 1);
        events := events || (tag || '{"type":"growth"}'::jsonb);
      end if;
    end if;

    if (id = 'R08' and source = id and not final_action) or (id = 'R11' and protected_id = id and spend) then
      if uses >= r.qty then raise exception using errcode = 'P0001', message = 'INVALID_RELIC'; end if;
      events := events || (tag || '{"type":"consume"}'::jsonb);
      if uses + 1 = r.qty then
        removed := removed || (tag || '{"reason":"depleted"}'::jsonb);
        continue;
      end if;
      x := x || jsonb_build_object('consumed_uses', uses + 1);
    end if;

    if id = 'R18' and protected_id = id and spend then
      if charges < 1 then raise exception using errcode = 'P0001', message = 'INVALID_RELIC'; end if;
      charges := charges - 1;
      x := x || jsonb_build_object('current_charges', charges);
      events := events || (tag || '{"type":"consume"}'::jsonb);
    end if;
    if id = 'R12' and not final_action and source = id then
      if stock < 1 then raise exception using errcode = 'P0001', message = 'INVALID_RELIC'; end if;
      x := x || jsonb_build_object('free_stock', stock - 1);
      if stock = 1 then x := x || '{"free_stock_order":null}'::jsonb; end if;
      events := events || (tag || '{"type":"consume"}'::jsonb);
    end if;

    if not final_action and (id in ('R18','R19') or (id = 'R12' and paid)) then
      progress := progress + 1;
      if progress >= r.period then
        progress := 0;
        if id = 'R12' then
          if stock = 0 then
            update public.game_saves set play_state = play_state || jsonb_build_object('effect_order',
              coalesce((play_state->>'effect_order')::bigint,0) + 1)
              where player_id = p_user returning (play_state->>'effect_order')::bigint into next_order;
            x := x || jsonb_build_object('free_stock_order', next_order);
          end if;
          x := x || jsonb_build_object('free_stock', stock + r.qty);
        else
          x := x || jsonb_build_object('current_charges', least(r.capacity, charges + r.qty));
        end if;
        if id = 'R12' or charges < r.capacity then
          events := events || (tag || '{"type":"charge"}'::jsonb);
        end if;
      end if;
      x := x || jsonb_build_object('trigger_progress', progress);
    end if;
    if x <> r.item then changed := changed || x; end if;
    items := items || x;
  end loop;
  perform public._relic_store(p_user, items);
  return jsonb_build_object('changed', changed, 'removed', removed, 'events', events);
end $$;
revoke all on function public._relic_after_action(uuid, text, jsonb) from public, anon, authenticated;
