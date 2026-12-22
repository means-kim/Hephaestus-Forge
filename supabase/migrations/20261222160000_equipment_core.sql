-- EQ-04~08: 장비 생성·강화 반영·이동·삭제 함수
--
-- 장비에는 공개 RPC가 없다. 다른 기능의 공개 RPC가 _run_request 안에서 아래 함수를 부른다.
--   _equipment_init_run(p_user): start_game에서 회차당 한 번. 이전 회차의 장비를 지우고 첫 장비를 만든다.
--   _equipment_create(p_user, 계승 단계 또는 null): 활성 장비를 지우거나 보관한 뒤에 부른다.
--   _equipment_apply_enhance(...): 파괴가 아닌 강화 결과를 반영한다.
--   _equipment_move(p_user, 장비 ID, 'active' 또는 'storage', 슬롯): 목적지에 장비가 있으면 서로 자리를 바꾼다.
--   _equipment_delete(p_user, 장비 ID 배열), _equipment_is_profitable(p_user, 장비 ID)
--   _equipment_snapshot(p_user): 장비가 바뀐 응답의 state_changes에 합친다.
--     active_equipment는 장비 객체 또는 null, storage는 슬롯 0~4 순서의 5칸 배열이고 빈 칸은 null이다.

-- 현재 저장을 잠그고 돌려준다.
create function public._equipment_lock(p_user uuid) returns public.game_saves
language plpgsql set search_path = '' as $$
declare
  v_save public.game_saves;
begin
  select * into v_save from public.game_saves g where g.player_id = p_user for update;
  if not found then
    raise exception using errcode = 'P0001', message = 'EQUIPMENT_NOT_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
  return v_save;
end $$;

-- 활성 또는 보관 장비를 찾는다. 없거나 다른 사람의 장비이면 거절한다.
create function public._equipment_find(p_save public.game_saves, p_equipment_id uuid) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  v_equipment jsonb;
begin
  select e.item into v_equipment from jsonb_array_elements(p_save.inventory_state || p_save.equipment_state) e (item)
    where (e.item ->> 'instance_id')::uuid = p_equipment_id;
  if v_equipment is null then
    raise exception using errcode = 'P0001', message = 'EQUIPMENT_NOT_FOUND', hint = 'INVALID_EQUIPMENT';
  end if;
  return v_equipment;
end $$;

create function public._equipment_snapshot(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select jsonb_build_object('active_equipment', nullif(g.equipment_state, '{}'), 'storage', (
      select jsonb_agg(e.item order by s.i) from generate_series(0, 4) s (i)
        left join jsonb_array_elements(g.inventory_state) e (item) on (e.item ->> 'slot_index')::integer = s.i))
    from public.game_saves g where g.player_id = p_user;
$$;

-- 일반 지급 단계. 도감은 시작 단계를 올리지 않는다(L_dex = 0).
create function public._equipment_initial_level(p_user uuid) returns integer
language plpgsql security definer set search_path = '' as $$
declare
  v_config jsonb;
begin
  select b.rule_data into v_config
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
      join public.balance_rules b on b.balance_version_id = r.balance_version_id
    where g.player_id = p_user and b.system_type = 'equipment' and b.content_id = 'equipment_config';
  if v_config is null then
    raise exception 'EQUIPMENT_CONFIG_MISSING';
  end if;
  return least((v_config ->> 'max_initial_level')::integer, greatest(0, (v_config ->> 'base_initial_level')::integer
    + (public._relic_modifiers(p_user, 'equipment_create') ->> 'initial_level_bonus')::integer));
end $$;

-- p_inherited_level은 시너지 S05가 계산한 계승 단계다. 일반 지급 상한을 적용하지 않는다.
create function public._equipment_create(p_user uuid, p_inherited_level integer default null) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves := public._equipment_lock(p_user);
  v_level integer := coalesce(p_inherited_level, public._equipment_initial_level(p_user));
begin
  if v_save.equipment_state <> '{}' then
    raise exception using errcode = 'P0001', message = 'ACTIVE_EQUIPMENT_EXISTS', hint = 'INVALID_GAME_STATE';
  end if;
  if v_level not between 0 and 49 then
    raise exception using errcode = 'P0001', message = 'INVALID_INITIAL_LEVEL', hint = 'INVALID_GAME_STATE';
  end if;

  update public.game_saves g
    set current_level = v_level, highest_level = greatest(g.highest_level, v_level), equipment_state = jsonb_build_object(
      'instance_id', gen_random_uuid(), 'equipment_id', 'EQ-' || lpad((v_level / 5 + 1)::text, 3, '0'),
      'initial_level', v_level, 'current_level', v_level, 'highest_level', v_level,
      'evolution_history', jsonb_build_array(v_level / 5), 'special_attempt_history', '[]'::jsonb,
      'protection_history', '[]'::jsonb, 'used_effects', '[]'::jsonb, 'created_at', now(), 'updated_at', now())
    where g.player_id = p_user;
  return public._equipment_snapshot(p_user);
end $$;

create function public._equipment_init_run(p_user uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
begin
  perform public._equipment_lock(p_user);
  if exists (select 1 from public.game_runs r where r.run_id = v_run_id and r.run_statistics @> '{"is_equipment_initialized": true}') then
    raise exception using errcode = 'P0001', message = 'EQUIPMENT_ALREADY_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
  update public.game_runs r set run_statistics = r.run_statistics || '{"is_equipment_initialized": true}' where r.run_id = v_run_id;
  update public.game_saves g set current_level = 0, highest_level = 0, equipment_state = '{}', inventory_state = '[]'
    where g.player_id = p_user;
  return public._equipment_create(p_user);
end $$;

-- 활성 장비의 단계와 기록을 바꾼다. p_protection_relic은 표시용 이력에만 남긴다.
create function public._equipment_apply_enhance(
  p_user uuid, p_equipment_id uuid, p_from_level integer, p_to_level integer, p_protection_relic text default null
) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_equipment jsonb := (public._equipment_lock(p_user)).equipment_state;
  v_grades integer;
  v_indices jsonb;
  v_boundaries jsonb;
begin
  if (v_equipment ->> 'instance_id')::uuid is distinct from p_equipment_id then
    raise exception using errcode = 'P0001', message = 'NOT_ACTIVE_EQUIPMENT', hint = 'INVALID_EQUIPMENT';
  end if;
  -- 100강은 99강의 최종 강화로만 도달한다.
  if ((v_equipment ->> 'current_level')::integer = p_from_level and p_from_level < 100
      and p_to_level between 0 and case p_from_level when 99 then 100 else 99 end) is not true then
    raise exception using errcode = 'P0001', message = 'INVALID_ENHANCE_LEVEL', hint = 'INVALID_GAME_STATE';
  end if;

  -- 올라가며 지난 외형 중 처음 도달한 것
  select coalesce(jsonb_agg(i order by i), '[]') into v_indices from generate_series(p_from_level / 5 + 1, p_to_level / 5) i
    where not v_equipment -> 'evolution_history' @> to_jsonb(i);
  -- 이번에 도전했거나 올라가며 지난 10단위 경계 중 처음인 것
  select coalesce(jsonb_agg(b order by b), '[]') into v_boundaries from generate_series(10, 100, 10) b
    where (b = p_from_level + 1 or b between p_from_level + 1 and p_to_level)
      and not v_equipment -> 'special_attempt_history' @> to_jsonb(b);
  -- 두 단계가 속한 등급의 수. 2이면 등급이 바뀐 것이다.
  select count(*) into v_grades
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
      join public.balance_rules b on b.balance_version_id = r.balance_version_id
    where g.player_id = p_user and b.system_type = 'equipment' and b.content_id = 'equipment_grades'
      and exists (select 1 from unnest(array[p_from_level, p_to_level]) l
        where l between (b.rule_data ->> 'min_level')::integer and (b.rule_data ->> 'max_level')::integer);

  update public.game_saves g
    set current_level = p_to_level, highest_level = greatest(g.highest_level, p_to_level), equipment_state = v_equipment || jsonb_build_object(
      'equipment_id', 'EQ-' || lpad((p_to_level / 5 + 1)::text, 3, '0'), 'current_level', p_to_level,
      'highest_level', greatest((v_equipment ->> 'highest_level')::integer, p_to_level),
      'evolution_history', (v_equipment -> 'evolution_history') || v_indices,
      'special_attempt_history', (v_equipment -> 'special_attempt_history') || v_boundaries,
      'protection_history', (v_equipment -> 'protection_history') || coalesce(to_jsonb(p_protection_relic), '[]'), 'updated_at', now())
    where g.player_id = p_user;
  return jsonb_build_object('appearance_changed', p_from_level / 5 <> p_to_level / 5, 'grade_changed', v_grades = 2,
    'first_reached_indices', v_indices, 'special_boundaries', v_boundaries, 'snapshot', public._equipment_snapshot(p_user));
end $$;

-- 위치만 바꾼다. 목적지에 있던 장비는 옮기는 장비의 원래 자리로 간다. 이미 그 자리에 있으면 그대로 둔다.
-- 빈 슬롯이어야 하는지와 귀속 버프 해제는 부르는 기능이 처리한다. p_location이 'active'이면 p_slot_index는 쓰지 않는다.
create function public._equipment_move(p_user uuid, p_equipment_id uuid, p_location text, p_slot_index integer) returns void
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves := public._equipment_lock(p_user);
  v_target jsonb := public._equipment_find(v_save, p_equipment_id);
  v_from integer := (v_target ->> 'slot_index')::integer;
  v_to integer;
  v_other jsonb;
  v_active jsonb;
  v_storage jsonb;
begin
  if (p_location = 'active' or p_location = 'storage' and p_slot_index between 0 and 4) is not true then
    raise exception using errcode = 'P0001', message = 'INVALID_SLOT', hint = 'INVALID_REQUEST';
  end if;
  -- 슬롯 번호가 null이면 활성 자리다.
  v_to := case p_location when 'storage' then p_slot_index end;
  if v_from is not distinct from v_to then
    return;
  end if;

  select e.item into v_other from jsonb_array_elements(v_save.inventory_state || v_save.equipment_state) e (item)
    where e.item <> '{}' and (e.item ->> 'slot_index')::integer is not distinct from v_to;
  if v_from is null and (v_target ->> 'current_level')::integer = 100
      or v_to is null and (v_other ->> 'current_level')::integer = 100 then
    raise exception using errcode = 'P0001', message = 'LEVEL_NOT_STORABLE', hint = 'INVALID_EQUIPMENT';
  end if;

  -- 활성 자리에서 온 장비는 보관 순서의 맨 뒤에 넣는다. 슬롯끼리 옮길 때는 순서를 유지한다.
  select jsonb_agg(case when p.slot is null then p.item - 'slot_index' - 'stored_order' else p.item || jsonb_build_object(
      'slot_index', p.slot, 'stored_order', coalesce((p.item ->> 'stored_order')::integer, o.next_order)) end)
    into v_storage
    from (values (v_target, v_to), (v_other, v_from)) p (item, slot),
      (select coalesce(max((e.item ->> 'stored_order')::integer), -1) + 1 as next_order from jsonb_array_elements(v_save.inventory_state) e (item)) o
    where p.item is not null;
  -- 옮기지 않은 장비를 더한 뒤 자리별로 나눈다.
  select v_storage || coalesce(jsonb_agg(e.item), '[]') into v_storage
    from jsonb_array_elements(v_save.inventory_state || v_save.equipment_state) e (item)
    where e.item <> '{}' and e.item <> v_target and e.item is distinct from v_other;
  select coalesce(jsonb_agg(e.item) filter (where not e.item ? 'slot_index') -> 0, '{}'),
      coalesce(jsonb_agg(e.item order by (e.item ->> 'slot_index')::integer) filter (where e.item ? 'slot_index'), '[]')
    into v_active, v_storage from jsonb_array_elements(v_storage) e (item);

  update public.game_saves g set equipment_state = v_active, inventory_state = v_storage,
      current_level = coalesce((v_active ->> 'current_level')::integer, g.current_level)
    where g.player_id = p_user;
end $$;

-- 정상 판매와 자동 보관의 공통 조건. 최초 지급 단계 그대로이면 무상 판매다.
create function public._equipment_is_profitable(p_user uuid, p_equipment_id uuid) returns boolean
language plpgsql security definer set search_path = '' as $$
declare
  v_equipment jsonb := public._equipment_find(public._equipment_lock(p_user), p_equipment_id);
  v_level integer := (v_equipment ->> 'current_level')::integer;
begin
  return v_level > (v_equipment ->> 'initial_level')::integer and v_level < 100;
end $$;

-- 판매하거나 파괴된 장비를 지운다. 하나라도 문제가 있으면 전부 거절한다. 장비의 사용·보호 이력도 함께 사라진다.
create function public._equipment_delete(p_user uuid, p_equipment_ids uuid[]) returns void
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves := public._equipment_lock(p_user);
  v_id uuid;
begin
  if coalesce(cardinality(p_equipment_ids), 0) = 0 then
    raise exception using errcode = 'P0001', message = 'NO_EQUIPMENT_TO_DELETE', hint = 'INVALID_REQUEST';
  end if;
  foreach v_id in array p_equipment_ids loop
    if (public._equipment_find(v_save, v_id) ->> 'current_level')::integer = 100 then
      raise exception using errcode = 'P0001', message = 'LEVEL_NOT_REMOVABLE', hint = 'INVALID_EQUIPMENT';
    end if;
  end loop;

  update public.game_saves g
    set equipment_state = case when (g.equipment_state ->> 'instance_id')::uuid = any (p_equipment_ids) then '{}' else g.equipment_state end,
      inventory_state = (select coalesce(jsonb_agg(e.item), '[]') from jsonb_array_elements(g.inventory_state) e (item)
        where (e.item ->> 'instance_id')::uuid <> all (p_equipment_ids))
    where g.player_id = p_user;
end $$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p
    where p.pronamespace = 'public'::regnamespace and p.proname like '\_equipment\_%' loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
