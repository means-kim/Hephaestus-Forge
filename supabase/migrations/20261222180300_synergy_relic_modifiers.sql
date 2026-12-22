-- REL-13. 기존 판매·장비 생성 반환값을 유지하고 강화에만 스냅샷을 분리해 넣는다.
-- 강화·판매가 확률 재분배, 최종 상한과 보상 조건을 적용한다.
create or replace function public._relic_modifiers(p_user uuid, p_context text, p_combo int default 0) returns jsonb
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
  return out_data || jsonb_build_object('applied', applied, 'free_sources', free,
    'synergy', public._synergy_active(p_user));
end $$;
revoke all on function public._relic_modifiers(uuid, text, int) from public, anon, authenticated;
