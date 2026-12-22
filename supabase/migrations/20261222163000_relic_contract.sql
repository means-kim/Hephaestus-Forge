-- REL-02·09·10·12: R19는 장비 인스턴스마다 한 번만 쓴다.
-- 판정은 읽기 전용이다. 장비 이력과 충전 차감은 정산 거래에서 함께 확정한다.
-- S04가 없을 때만 강화가 drop을 요청한다. 실패 후 안전 구간과 B08은 강화 담당이다.
create or replace function public._relic_protect(p_user uuid, p_kind text, p_equipment_id uuid, p_level int, p_is_final boolean)
returns jsonb language plpgsql set search_path = '' as $$
declare
  r record;
  kind text;
  loss int := 0;
begin
  for r in select * from public._relic_effects(p_user)
    where not p_is_final or (effect->>'applies_final')::boolean order by item->>'slot_index'
  loop
    if p_kind = 'break' then
      if r.item->>'relic_id' = 'R11' and (r.item->>'consumed_uses')::int < r.qty then
        kind := 'full';
      elsif r.item->>'relic_id' = 'R18' and (r.item->>'current_charges')::int > 0 then
        kind := 'full';
      elsif r.effect->>'effect_type' = 'break_replacement' and not p_is_final and p_level < 99
          and (r.item->>'current_charges')::int > 0 then
        if exists (select from public.game_saves s
            where s.player_id = p_user and (s.equipment_state->>'instance_id')::uuid = p_equipment_id
              and jsonb_typeof(s.equipment_state->'used_effects') = 'array'
              and not ((s.equipment_state->'used_effects') ? 'R19')) then
          kind := 'replace_drop';
          -- _relic_effects는 계약의 하락률을 증폭하지 않는다.
          loss := greatest(1, round(p_level * r.val)::int);
        end if;
      end if;
    elsif p_kind = 'drop' and r.item->>'relic_id' = 'R16' then
      if random() < least((r.effect->>'cap')::numeric, r.val) then kind := 'drop_nullify'; end if;
    end if;
    if kind is not null then
      return jsonb_build_object('protected', true, 'relic_id', r.item->>'relic_id',
        'slot_index', r.item->'slot_index', 'type', kind, 'drop_level', loss);
    end if;
  end loop;
  return '{"protected":false,"relic_id":null,"slot_index":null,"type":null,"drop_level":0}';
end $$;
revoke all on function public._relic_protect(uuid, text, uuid, int, boolean) from public, anon, authenticated;

-- 시너지 commit 이후, 행동 시작 때의 배율과 보호 판정으로 한 번만 정산한다.
create or replace function public._relic_after_action(p_user uuid, p_context text, p_payload jsonb) returns jsonb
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
  contract_used boolean := false;
begin
  if p_context = 'sell' then return '{"changed":[],"removed":[],"events":[]}'; end if;
  if p_context is distinct from 'enhance' then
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

    if id = 'R19' and protected_id = id then
      if final_action or (p_payload#>>'{protection,type}') is distinct from 'replace_drop'
          or (p_payload#>'{protection,slot_index}') is distinct from (x->'slot_index')
          or coalesce((p_payload->>'is_real_break')::boolean,false) then
        raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
      end if;
      -- 장비가 교체됐거나 이미 계약한 장비면 충전도 이력도 바꾸지 않는다.
      update public.game_saves s
        set equipment_state = jsonb_set(s.equipment_state, '{used_effects}',
          (s.equipment_state->'used_effects') || '["R19"]'::jsonb)
        where s.player_id = p_user
          and (s.equipment_state->>'instance_id')::uuid = (p_payload->>'equipment_id')::uuid
          and jsonb_typeof(s.equipment_state->'used_effects') = 'array'
          and not ((s.equipment_state->'used_effects') ? 'R19');
      if not found then raise exception using errcode = 'P0001', message = 'INVALID_EQUIPMENT'; end if;
      contract_used := true;
    end if;
    -- S03의 미소모는 R11·R18에만 적용한다.
    if protected_id = id and (id = 'R19' or (id = 'R18' and spend)) then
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
  if protected_id = 'R19' and not contract_used then
    raise exception using errcode = 'P0001', message = 'INVALID_RELIC';
  end if;
  perform public._relic_store(p_user, items);
  return jsonb_build_object('changed', changed, 'removed', removed, 'events', events);
end $$;
revoke all on function public._relic_after_action(uuid, text, jsonb) from public, anon, authenticated;
