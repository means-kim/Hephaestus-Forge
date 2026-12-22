-- CORE-05: 회차 상태 확인과 강화 기록
--
-- 회차 종료 횟수, 클리어 횟수, 최단 시간은 여기서 다루지 않는다. FLW-10의 _run_finish만 확정한다.
-- game_saves에는 highest_level >= current_level 제약이 있다.
-- current_level을 올리는 함수는 같은 update에서 highest_level = greatest(highest_level, 새 단계)도 함께 써야 한다.

-- 진행 중인 회차 ID를 돌려준다. 없으면 INVALID_GAME_STATE로 거절한다.
create function public._run_assert_in_progress(p_user uuid) returns uuid
language plpgsql set search_path = '' as $$
declare
  v_run_id uuid;
begin
  select r.run_id into v_run_id
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user and r.status = 'in_progress';
  if v_run_id is null then
    raise exception using errcode = 'P0001', message = 'INVALID_GAME_STATE';
  end if;
  return v_run_id;
end $$;

-- 강화 한 번의 최고 단계, 대장간 단계, 콤보와 결과별 횟수를 기록한다. 자동 보관과 판매 전에 한 번만 부른다.
--   p_level: 강화 결과 단계. 실제 파괴는 파괴 직전 단계다.
--   p_result: 방어를 적용하기 전의 최초 판정
--   p_is_real_break: 방어하지 못하고 장비가 실제로 파괴됐는지 여부
-- 회차의 attempt_count와 free_attempt_count는 강화 RPC가 올린다(강화 ADR §2.5의 18단계).
create function public._run_record_enhance(
  p_user uuid, p_level integer, p_combo integer, p_result text, p_is_real_break boolean, p_is_final boolean
) returns void
language plpgsql set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
  v_stats jsonb;
  v_forge_stage integer;
  v_keys text[];
  v_key text;
begin
  -- 아래 두 오류는 공개 코드가 아니므로 거래 전체가 취소된다.
  if (p_result in ('great_success', 'success', 'failure', 'slip', 'great_failure', 'destroy')) is not true then
    raise exception 'UNKNOWN_ENHANCE_RESULT: %', p_result;
  end if;
  if p_is_real_break and p_result <> 'destroy' then
    raise exception 'REAL_BREAK_WITHOUT_DESTROY: %', p_result;
  end if;

  select r.run_statistics, max(b.rule_level) into v_stats, v_forge_stage
    from public.game_runs r
    left join public.balance_rules b on b.balance_version_id = r.balance_version_id
      and b.system_type = 'game_start' and b.content_id = 'forge_stage'
      and (b.rule_data ->> 'required_level')::integer <= p_level
    where r.run_id = v_run_id
    group by r.run_id;
  if v_forge_stage is null then
    raise exception 'FORGE_STAGE_RULE_MISSING';
  end if;

  update public.game_saves g set
    highest_level = greatest(g.highest_level, p_level),
    forge_stage = greatest(g.forge_stage, v_forge_stage),
    current_combo = p_combo,
    updated_at = now()
    where g.player_id = p_user;

  -- 파괴 판정은 실제 파괴와 파괴 방어로 나눠 센다.
  v_keys := array[case
    when p_result <> 'destroy' then p_result
    when p_is_real_break then 'destruction'
    else 'protection' end || '_count'];
  if p_is_final then
    v_keys := v_keys || 'final_attempt_count'::text;
    if p_is_real_break then
      v_keys := v_keys || 'final_destruction_count'::text;
    end if;
  end if;
  foreach v_key in array v_keys loop
    v_stats := v_stats || jsonb_build_object(v_key, coalesce((v_stats ->> v_key)::bigint, 0) + 1);
  end loop;
  update public.game_runs r
    set run_statistics = v_stats || jsonb_build_object('max_combo', greatest((v_stats ->> 'max_combo')::integer, p_combo))
    where r.run_id = v_run_id;

  update public.player_statistics s set
    total_attempts = s.total_attempts + 1,
    total_destructions = s.total_destructions + p_is_real_break::integer,
    highest_level = greatest(s.highest_level, p_level),
    max_combo = greatest(s.max_combo, p_combo),
    updated_at = now()
    where s.player_id = p_user;
end $$;

revoke all on function public._run_assert_in_progress(uuid) from public, anon, authenticated;
revoke all on function public._run_record_enhance(uuid, integer, integer, text, boolean, boolean) from public, anon, authenticated;
