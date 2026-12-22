-- BUF-19, CDX-12: 강화 RPC가 쓰는 버프 함수
--
--   _buff_generate: 추첨한 버프를 도감에 등록하고, 새 성장률로 횟수와 지속 시간을 정한다. 반환을 {"events", "codex_events"}로 바꾼다.
--   _buff_sync_timer(p_user, {"instance_id", "elapsed_ms"} 또는 null): 입력 시점의 B02 경과 시간을 저장한다. 다 쓴 B02는 지우고 종료 이벤트를 돌려준다.

-- 파괴 보상을 뽑아 저장하고 획득 이벤트와 도감 이벤트를 돌려준다. 이전 파괴 버프는 이미 지워져 있어야 한다.
create or replace function public._buff_generate(p_user uuid, p_break_level integer, p_initial_level integer, p_is_s04_active boolean) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_rule jsonb;
  v_target integer;
  v_candidates jsonb;
  v_category text;
  v_drawn jsonb;
  v_buffs jsonb := '[]';
  v_codex jsonb;
  v_growth numeric;
  v_order bigint;
begin
  select * into v_save from public.game_saves g where g.player_id = p_user for update;
  if (v_save.equipment_state ? 'instance_id' and v_save.destruction_buffs = '[]') is not true then
    raise exception using errcode = 'P0001', message = 'BUFF_GENERATE_STATE', hint = 'INVALID_GAME_STATE';
  end if;
  -- 최초 지급 단계 이하에서 파괴되면 보상이 없다. 100강은 대상이 아니다.
  if (p_break_level > p_initial_level and p_break_level < 100) is not true then
    return '{"events": [], "codex_events": []}';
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

  -- 이번에 처음 등록한 버프의 성장도 이번 지급에 반영한다.
  v_codex := public._codex_finalize(p_user, public._codex_register_buffs(p_user, v_buffs, (v_rule ->> 'level')::integer));
  v_growth := (v_codex #>> '{codex,growth,buff_bonus}')::numeric;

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
  return jsonb_build_object('codex_events', v_codex -> 'codex_events', 'events', (
    select coalesce(jsonb_agg(public._buff_event('acquire', e.item, e.item, 'destroyed') order by e.i), '[]')
      from jsonb_array_elements(v_buffs) with ordinality e (item, i)));
end $$;

create function public._buff_sync_timer(p_user uuid, p_sample jsonb) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_buffs jsonb;
  v_buff jsonb;
  v_elapsed integer;
begin
  select g.destruction_buffs into v_buffs from public.game_saves g where g.player_id = p_user for update;
  select b into v_buff from jsonb_array_elements(v_buffs) b where b ->> 'buff_id' = 'B02';
  -- B02가 없을 때만 표본을 비울 수 있다.
  if nullif(p_sample, 'null') is null and v_buff is null then
    return '[]';
  end if;
  if (jsonb_typeof(p_sample -> 'elapsed_ms') = 'number' and p_sample -> 'instance_id' = v_buff -> 'instance_id') is not true then
    raise exception using errcode = 'P0001', message = 'BUFF_TIMER_MISMATCH', hint = 'INVALID_REQUEST';
  end if;
  -- 지속 시간을 넘는 값은 모두 만료이므로 줄여서 담는다.
  v_elapsed := floor(least((p_sample ->> 'elapsed_ms')::numeric, (v_buff ->> 'duration_ms')::numeric));
  if v_elapsed < (v_buff ->> 'elapsed_ms')::integer then
    raise exception using errcode = 'P0001', message = 'BUFF_TIMER_REVERSED', hint = 'INVALID_REQUEST';
  end if;

  update public.game_saves g set destruction_buffs = (
      select coalesce(jsonb_agg(case when b = v_buff then b || jsonb_build_object('elapsed_ms', v_elapsed) else b end order by i), '[]')
        from jsonb_array_elements(v_buffs) with ordinality e (b, i) where b <> v_buff or v_elapsed < (v_buff ->> 'duration_ms')::integer)
    where g.player_id = p_user;
  if v_elapsed < (v_buff ->> 'duration_ms')::integer then
    return '[]';
  end if;
  return jsonb_build_array(public._buff_event('end', v_buff, null, 'expired'));
end $$;

revoke all on function public._buff_generate(uuid, integer, integer, boolean) from public, anon, authenticated;
revoke all on function public._buff_sync_timer(uuid, jsonb) from public, anon, authenticated;
