-- BUF-02~10: 파괴 버프 규칙, 저장 검사와 지급·소모·종료 함수
--
-- 버프에는 공개 RPC가 없다. 다른 기능의 공개 RPC가 _run_request 안에서 아래 함수를 부른다.
--   _buff_init_run(p_user): start_game에서 회차 시작 때. 게임 오버와 게임 재실행 정리에는 _buff_clear_destruction을 쓴다.
--   _buff_clear_destruction(p_user, 종료 사유): 실제 파괴에서는 지급 자격과 관계없이 먼저 부른다.
--   _buff_generate(p_user, 파괴 직전 단계, 파괴된 장비의 최초 단계, S04 활성 여부): 새 장비를 만든 뒤에 부른다.
--   _buff_on_equipment_left(p_user, 장비 ID): 활성 장비를 판매·보관·교체하기 전에 부른다.
--   _buff_consume(p_user, 이번 강화에 쓴 버프 ID 배열, 강화 결과 단계): 장비 단계를 반영한 뒤에 부른다.
--   _buff_snapshot(p_user): 버프가 바뀐 응답의 state_changes.buffs
-- 지급·소모·종료 함수는 연출용 result.buff_events에 넣을 이벤트 배열을 돌려준다.
--
-- destruction_buffs 원소의 모양
--   instance_id uuid, buff_id text, level int, granted_uses·remaining_uses int(횟수형만), duration_ms·elapsed_ms int(B02만),
--   target_level int(B07만), equipment_instance_id uuid(B04·B07만), acquired_order bigint, granted_at

-- rule_level은 버프 번호다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'buff', 'buff_definitions', d.i, jsonb_build_object('buff_id', 'B0' || d.i, 'name', d.name, 'description', d.description,
    'category', d.category, 'duration_type', d.duration_type, 'effect_type', d.effect_type, 'is_equipment_bound', d.is_bound,
    'applies_final', d.applies_final, 'color_hex', d.color, 'asset_key', 'buff_b0' || d.i)
  from (values
    (1, '니케의 승전가', '승리의 여신 니케의 축복으로 강화 성공 확률이 증가한다.', 'basic', 'uses', 'success_add', false, true, '#FFD65A'),
    (2, '케라우노스의 강림', '제우스의 번개가 대장간에 내려와 대성공 확률을 증가시킨다.', 'enhanced', 'time', 'great_success_add', false, false, '#52BFFF'),
    (3, '아이기스의 가호', '아이기스의 신성한 힘이 장비를 파괴의 위험으로부터 보호한다.', 'basic', 'uses', 'break_reduction', false, true, '#FFF2C2'),
    (4, '모이라이의 섭리', '운명의 여신들이 장비에 깃든 불운을 약화시킨다.', 'basic', 'equipment', 'slip_great_fail_reduction', true, false, '#B77AFF'),
    (5, '아폴론의 신탁', '아폴론의 신탁이 내려와 강화의 성공을 보장한다.', 'special', 'uses', 'guaranteed_success', false, false, '#FFF5AA'),
    (6, '티탄의 권능', '티탄의 압도적인 힘이 망치에 깃들어 대성공의 위력을 증가시킨다.', 'enhanced', 'conditional', 'great_success_level_add', false, false, '#FF9845'),
    (7, '프로메테우스의 신화', '프로메테우스가 전해준 불꽃으로 잃어버린 힘을 빠르게 되찾는다.', 'special', 'equipment', 'success_level_add', true, false, '#FF493D'),
    (8, '아틀라스의 인내', '아틀라스의 강인한 인내가 장비의 강화 단계 하락을 막아준다.', 'enhanced', 'conditional', 'drop_protection', false, false, '#8DD7FF')
  ) d (i, name, description, category, duration_type, effect_type, is_bound, applies_final, color);

-- rule_level은 버프 번호 × 10 + 레벨이다. 확률은 0.05가 5%p 또는 5%이고, 쓰지 않는 값은 null이다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'buff', 'buff_levels', v.i * 10 + l.level, jsonb_build_object('buff_id', 'B0' || v.i, 'level', l.level,
    'effect_value', v.effect_values[l.level], 'uses', v.uses[l.level], 'duration_ms', v.durations[l.level])
  from (values
    (1, array[0.05, 0.08, 0.12, 0.16, 0.20], array[5, 8, 10, 15, 20], null::integer[]),
    (2, array[0.05, 0.08, 0.12, 0.16, 0.20], null, array[5000, 7000, 10000, 12000, 15000]),
    (3, array[0.10, 0.20, 0.30, 0.40, 0.50], array[5, 8, 10, 15, 20], null),
    (4, array[0.15, 0.25, 0.40, 0.55, 0.70], null, null),
    (5, null, array[1, 2, 3, 5, 7], null),
    (6, array[1, 2, 3, 5, 8], array[1, 2, 3, 4, 5], null),
    (7, array[1, 1, 2, 2, 3], null, null),
    (8, null, array[1, 2, 3, 5, 8], null)
  ) v (i, effect_values, uses, durations) cross join generate_series(1, 5) l (level);

-- rule_level은 구간의 시작 단계다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'buff', 'buff_drop_rules', d.min_level, jsonb_build_object('min_level', d.min_level, 'max_level', d.max_level, 'level', d.level,
    'count', d.count, 'weights', jsonb_build_object('basic', d.basic, 'enhanced', d.enhanced, 'special', d.special), 'guaranteed_special', d.guaranteed)
  from (values (1, 4, 1, 1, 70, 25, 5, 0), (5, 14, 1, 1, 65, 30, 5, 0), (15, 29, 2, 1, 55, 35, 10, 0), (30, 49, 3, 1, 45, 40, 15, 0),
    (50, 74, 4, 2, 35, 40, 25, 0), (75, 98, 5, 3, 25, 40, 35, 0), (99, 99, 5, 4, 20, 35, 45, 1)
  ) d (min_level, max_level, level, count, basic, enhanced, special, guaranteed);

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data) values ('0.1.0', 'buff', 'buff_config',
  '{"target_level_ratio": 0.8, "max_visible_count": 8, "blink_seconds": 5, "level_colors": ["#929292", "#34D5BF", "#AF66FF", "#FFC542", "#F03254"],
    "acquire_seconds": [0.3, 0.5, 0.7, 1.0], "destroy_max_seconds": 1.5, "final_destroy_max_seconds": 3.0}');

-- 회차 버전의 버프 규칙
create function public._buff_rules(p_user uuid, p_content_id text) returns setof jsonb
language sql stable set search_path = '' as $$
  select b.rule_data from public.game_saves g join public.game_runs r on r.run_id = g.run_id
      join public.balance_rules b on b.balance_version_id = r.balance_version_id
    where g.player_id = p_user and b.system_type = 'buff' and b.content_id = p_content_id
    order by b.rule_level;
$$;

-- 버프 하나의 모양과 종류별 값을 검사한다. 문제가 있으면 이유를, 없으면 null을 돌려준다.
create function public._buff_object_error(p_buff jsonb) returns text
language plpgsql immutable set search_path = '' as $$
declare
  v_id text := p_buff ->> 'buff_id';
begin
  if (p_buff ->> 'instance_id')::uuid is null or (p_buff ->> 'acquired_order')::bigint is null then
    return 'INSTANCE';
  end if;
  if (v_id ~ '^B0[1-8]$' and (p_buff ->> 'level')::integer between 1 and 5) is not true then
    return 'KIND';
  end if;
  -- 다 쓴 버프는 남기지 않는다.
  if (case when v_id in ('B01', 'B03', 'B05', 'B06', 'B08') then (p_buff ->> 'remaining_uses')::integer between 1 and (p_buff ->> 'granted_uses')::integer
      else p_buff ->> 'remaining_uses' is null end) is not true then
    return 'USES';
  end if;
  if (case v_id when 'B02' then (p_buff ->> 'elapsed_ms')::integer >= 0 and (p_buff ->> 'elapsed_ms')::integer < (p_buff ->> 'duration_ms')::integer
      else p_buff ->> 'duration_ms' is null end) is not true then
    return 'TIME';
  end if;
  if (v_id in ('B04', 'B07')) <> (p_buff ->> 'equipment_instance_id' is not null) or (v_id = 'B07') <> (p_buff ->> 'target_level' is not null) then
    return 'BINDING';
  end if;
  return null;
end $$;

-- 커밋 직전에 최종 상태를 검사한다. 귀속 버프는 활성 장비의 것만 남아 있어야 한다.
create function public._buff_check_save() returns trigger
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_error text;
begin
  select * into v_save from public.game_saves g where g.player_id = new.player_id;
  if not found then
    return null;
  end if;
  select coalesce(min(public._buff_object_error(e.item)), case
      when count(*) > 4 then 'COUNT'
      when count(*) <> count(distinct e.item ->> 'buff_id') then 'DUPLICATE_BUFF'
      when count(*) <> count(distinct e.item ->> 'instance_id') then 'DUPLICATE_INSTANCE'
      when bool_or(e.item ->> 'equipment_instance_id' <> coalesce(v_save.equipment_state ->> 'instance_id', '')) then 'NOT_ACTIVE_EQUIPMENT' end)
    into v_error from jsonb_array_elements(v_save.destruction_buffs) e (item);
  if v_error is not null then
    raise exception 'BUFF_STATE_INVALID: %', v_error;
  end if;
  return null;
end $$;

create constraint trigger check_buffs after insert or update of destruction_buffs, equipment_state
  on public.game_saves deferrable initially deferred for each row execute function public._buff_check_save();

create function public._buff_event(p_type text, p_buff jsonb, p_after jsonb, p_reason text) returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object('type', p_type, 'instance_id', p_buff -> 'instance_id', 'buff_id', p_buff -> 'buff_id', 'level', p_buff -> 'level',
    'before_uses', p_buff -> 'remaining_uses', 'after_uses', p_after -> 'remaining_uses', 'reason', p_reason);
$$;

-- 조건에 맞는 버프를 지우고 종료 이벤트를 돌려준다. p_equipment_id가 null이면 모두 지운다.
create function public._buff_remove(p_user uuid, p_equipment_id uuid, p_reason text) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_buffs jsonb;
  v_events jsonb;
begin
  select g.destruction_buffs into v_buffs from public.game_saves g where g.player_id = p_user for update;
  if not found then
    raise exception using errcode = 'P0001', message = 'BUFF_NOT_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
  select coalesce(jsonb_agg(public._buff_event('end', e.item, null, p_reason) order by e.i) filter (where t.is_removed), '[]'),
      coalesce(jsonb_agg(e.item order by e.i) filter (where not t.is_removed), '[]')
    into v_events, v_buffs
    from jsonb_array_elements(v_buffs) with ordinality e (item, i)
      cross join lateral (select p_equipment_id is null or coalesce((e.item ->> 'equipment_instance_id')::uuid = p_equipment_id, false)) t (is_removed);
  update public.game_saves g set destruction_buffs = v_buffs where g.player_id = p_user;
  return v_events;
end $$;

-- p_reason: 'destroyed'(실제 파괴), 'run_ended'(게임 오버), 'restarted'(게임 재실행·새로고침)
create function public._buff_clear_destruction(p_user uuid, p_reason text) returns jsonb
language sql security definer set search_path = '' as $$
  select public._buff_remove(p_user, null, p_reason);
$$;

create function public._buff_init_run(p_user uuid) returns void
language plpgsql security definer set search_path = '' as $$
begin
  perform public._run_assert_in_progress(p_user);
  perform public._buff_remove(p_user, null, 'run_ended');
end $$;

create function public._buff_on_equipment_left(p_user uuid, p_equipment_id uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
begin
  if p_equipment_id is null then
    raise exception using errcode = 'P0001', message = 'EQUIPMENT_ID_REQUIRED', hint = 'INVALID_EQUIPMENT';
  end if;
  return public._buff_remove(p_user, p_equipment_id, 'equipment_left');
end $$;

-- 파괴 보상을 뽑아 저장하고 획득 이벤트를 돌려준다. 이전 파괴 버프는 이미 지워져 있어야 한다.
create function public._buff_generate(p_user uuid, p_break_level integer, p_initial_level integer, p_is_s04_active boolean) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_rule jsonb;
  v_target integer;
  v_candidates jsonb;
  v_category text;
  v_drawn jsonb;
  v_buffs jsonb := '[]';
  -- 도감 성장률. CDX-12에서 전체 추첨 뒤 _codex_register_buffs와 _codex_finalize의 결과로 바꾼다.
  v_growth numeric := 0;
  v_order bigint;
begin
  select * into v_save from public.game_saves g where g.player_id = p_user for update;
  if (v_save.equipment_state ? 'instance_id' and v_save.destruction_buffs = '[]') is not true then
    raise exception using errcode = 'P0001', message = 'BUFF_GENERATE_STATE', hint = 'INVALID_GAME_STATE';
  end if;
  -- 최초 지급 단계 이하에서 파괴되면 보상이 없다. 100강은 대상이 아니다.
  if (p_break_level > p_initial_level and p_break_level < 100) is not true then
    return '[]';
  end if;

  select r into strict v_rule from public._buff_rules(p_user, 'buff_drop_rules') r
    where p_break_level between (r ->> 'min_level')::integer and (r ->> 'max_level')::integer;
  select floor(p_break_level * (r ->> 'target_level_ratio')::numeric) into strict v_target from public._buff_rules(p_user, 'buff_config') r;
  select jsonb_agg(d) into v_candidates from public._buff_rules(p_user, 'buff_definitions') d
    where not (d ->> 'buff_id' = 'B08' and coalesce(p_is_s04_active, false))
      and not (d ->> 'buff_id' = 'B07' and (v_save.equipment_state ->> 'current_level')::integer >= v_target);

  for v_draw in 1..(v_rule ->> 'count')::integer loop
    -- 남은 후보가 있는 분류만 기존 가중치 비율로 뽑는다. -ln(난수) / 가중치가 가장 작은 것을 고르면 가중치에 비례한다.
    select c.category into v_category
      from (select distinct d ->> 'category' as category from jsonb_array_elements(v_candidates) d) c
      where (v_rule #>> array['weights', c.category])::numeric > 0
      order by case when v_draw <= (v_rule ->> 'guaranteed_special')::integer and c.category = 'special' then -1
        else -ln(1 - random()) / (v_rule #>> array['weights', c.category])::float8 end
      limit 1;
    exit when not found;
    select d into v_drawn from jsonb_array_elements(v_candidates) d where d ->> 'category' = v_category order by random() limit 1;
    select coalesce(jsonb_agg(d), '[]') into v_candidates from jsonb_array_elements(v_candidates) d where d <> v_drawn;
    v_buffs := v_buffs || v_drawn;
  end loop;

  -- 전부 뽑은 뒤 같은 성장률로 횟수와 지속 시간을 확정하고 공통 획득 순서를 붙인다.
  v_order := coalesce((v_save.play_state ->> 'effect_order')::bigint, 0);
  select coalesce(jsonb_agg(jsonb_strip_nulls(jsonb_build_object('instance_id', gen_random_uuid(), 'buff_id', d.item -> 'buff_id', 'level', l.item -> 'level',
      'granted_uses', u.uses, 'remaining_uses', u.uses,
      'duration_ms', round((l.item ->> 'duration_ms')::numeric * (1 + v_growth))::integer,
      'elapsed_ms', case when l.item ->> 'duration_ms' is not null then 0 end,
      'target_level', case when d.item ->> 'buff_id' = 'B07' then v_target end,
      'equipment_instance_id', case when (d.item ->> 'is_equipment_bound')::boolean then v_save.equipment_state -> 'instance_id' end,
      'acquired_order', v_order + d.i, 'granted_at', now())) order by d.i), '[]')
    into v_buffs
    from jsonb_array_elements(v_buffs) with ordinality d (item, i)
      join public._buff_rules(p_user, 'buff_levels') l (item) on l.item -> 'buff_id' = d.item -> 'buff_id' and l.item -> 'level' = v_rule -> 'level'
      cross join lateral (select floor((l.item ->> 'uses')::numeric * (1 + v_growth) + 0.5)::integer) u (uses);
  update public.game_saves g set destruction_buffs = v_buffs,
      play_state = g.play_state || jsonb_build_object('effect_order', v_order + jsonb_array_length(v_buffs))
    where g.player_id = p_user;
  return (select coalesce(jsonb_agg(public._buff_event('acquire', e.item, e.item, 'destroyed') order by e.i), '[]')
    from jsonb_array_elements(v_buffs) with ordinality e (item, i));
end $$;

-- 이번 강화에 실제로 쓴 횟수형 버프를 1회씩 줄이고 다 쓴 것을 지운다. B07은 목표 단계에 닿으면 끝난다.
-- 실제 파괴이면 p_result_level에 null을 넘기고, 이어서 _buff_clear_destruction을 부른다.
create function public._buff_consume(p_user uuid, p_used_ids uuid[], p_result_level integer) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_before jsonb;
  v_buff jsonb;
  v_after jsonb;
  v_buffs jsonb := '[]';
  v_events jsonb := '[]';
begin
  select g.destruction_buffs into v_before from public.game_saves g where g.player_id = p_user for update;
  -- 없는 버프를 썼다면 강화 처리의 오류이므로 거래 전체를 취소한다.
  if exists (select 1 from unnest(p_used_ids) u (id) where not exists (
      select 1 from jsonb_array_elements(v_before) b where (b ->> 'instance_id')::uuid = u.id and b ? 'remaining_uses')) then
    raise exception 'BUFF_NOT_CONSUMABLE: %', p_used_ids;
  end if;

  for v_buff in select b from jsonb_array_elements(v_before) with ordinality t (b, i) order by i loop
    v_after := v_buff;
    if (v_buff ->> 'instance_id')::uuid = any (p_used_ids) then
      v_after := v_buff || jsonb_build_object('remaining_uses', (v_buff ->> 'remaining_uses')::integer - 1);
      v_events := v_events || public._buff_event('consume', v_buff, v_after, 'enhance');
    end if;
    if (v_after ->> 'remaining_uses')::integer = 0 then
      v_events := v_events || public._buff_event('end', v_after, null, 'used_up');
    elsif (v_buff ->> 'target_level')::integer <= p_result_level then
      v_events := v_events || public._buff_event('end', v_after, null, 'target_reached');
    else
      v_buffs := v_buffs || v_after;
    end if;
  end loop;
  update public.game_saves g set destruction_buffs = v_buffs where g.player_id = p_user;
  return v_events;
end $$;

-- 화면에 표시할 일시 효과 전체. 획득 순서로 정렬하고 지금 적용할 수 없는 사유를 붙인다.
--   reason: FINAL_ENHANCE(99강에 적용되지 않음), REPLACED(대성공·성공 보장이 대신함)
create function public._buff_snapshot(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  with save as (select g.*, coalesce((g.equipment_state ->> 'current_level')::integer = 99, false) as is_final,
      g.pending_effects @> '[{"effect_id": "SB04"}]' as has_great, g.destruction_buffs @> '[{"buff_id": "B05"}]' as has_success
    from public.game_saves g where g.player_id = p_user),
  effects as (
    select 'destruction' as source_type, b ->> 'buff_id' as source_id, b ->> 'instance_id' as instance_id, b -> 'level' as level,
        b -> 'remaining_uses' as remaining_uses, (b ->> 'duration_ms')::integer as duration_ms, (b ->> 'elapsed_ms')::integer as elapsed_ms,
        b -> 'target_level' as target_level, b ->> 'equipment_instance_id' as equipment_instance_id, (b ->> 'acquired_order')::bigint as acquired_order
      from save, jsonb_array_elements(save.destruction_buffs) b
    union all select 'synergy', p ->> 'effect_id', null, null, p -> 'remaining_uses', null, null, null, p ->> 'equipment_instance_id', (p ->> 'acquired_order')::bigint
      from save, jsonb_array_elements(save.pending_effects) p
    union all select 'relic', r ->> 'relic_id', null, null, r -> 'free_stock', null, null, null, null, (r ->> 'free_stock_order')::bigint
      from save, jsonb_array_elements(save.relic_state) r where r ->> 'relic_id' = 'R12' and (r ->> 'free_stock')::integer > 0),
  judged as (select e.*, case
      when s.is_final then case when e.source_id not in ('B01', 'B03') then 'FINAL_ENHANCE' end
      when s.has_great and e.source_id not in ('SB04', 'SB02', 'B06', 'R12') then 'REPLACED'
      when s.has_success and e.source_id in ('B01', 'B03', 'B04', 'B08', 'SB03') then 'REPLACED' end as reason
    from effects e cross join save s)
  select coalesce(jsonb_agg(jsonb_build_object('source_type', j.source_type, 'source_id', j.source_id, 'instance_id', j.instance_id, 'level', j.level,
      'remaining_uses', j.remaining_uses, 'duration_ms', j.duration_ms, 'remaining_ms', j.duration_ms - j.elapsed_ms, 'target_level', j.target_level,
      'equipment_instance_id', j.equipment_instance_id, 'acquired_order', j.acquired_order, 'applicable', j.reason is null, 'reason', j.reason)
      order by j.acquired_order, j.source_id), '[]')
    from judged j;
$$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p
    where p.pronamespace = 'public'::regnamespace and p.proname like '\_buff\_%' loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
