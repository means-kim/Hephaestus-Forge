-- CUR-01~06: 재화 규칙과 지급·차감 함수
--
-- 재화에는 공개 RPC가 없다. 다른 기능의 공개 RPC가 _run_request 안에서 아래 네 함수를 부른다.
--   _currency_init_run(p_user, 골드 보너스, 에테르 보너스): start_game에서 회차당 한 번
--   _currency_earn / _currency_spend(p_user, 'gold' 또는 'ether', 금액, 사유): 결과의 overflow와 is_first_sale_ether를 호출한 기능이 쓴다.
--   _currency_snapshot(p_user): 재화가 바뀐 응답의 state_changes.currency
-- 분석용 currency_logs 기록은 ANA-10에서 더한다.

-- notice_duration은 UI 검증 전 임시값이다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data) values ('0.1.0', 'currency', 'currency_config',
  '{"initial_gold": 1000, "initial_ether": 0, "max_gold": 99999999999, "max_ether": 999, "gold_warning_multiplier": 5,
    "display_decimal_places": 2, "notice_duration": 1.5, "is_placeholder": true}');

create function public._currency_config(p_run_id uuid) returns jsonb
language plpgsql set search_path = '' as $$
declare
  v_config jsonb;
begin
  select b.rule_data into v_config
    from public.game_runs r join public.balance_rules b on b.balance_version_id = r.balance_version_id
    where r.run_id = p_run_id and b.system_type = 'currency' and b.content_id = 'currency_config';
  if v_config is null then
    raise exception 'CURRENCY_CONFIG_MISSING';
  end if;
  return v_config;
end $$;

-- 인자를 검사하고 현재 저장을 잠근 뒤 회차와 잔액을 돌려준다.
create function public._currency_lock(
  p_user uuid, p_currency text, p_amount bigint, p_reason text, p_reasons text[], out run_id uuid, out balance bigint
)
language plpgsql set search_path = '' as $$
begin
  if (p_currency in ('gold', 'ether') and p_reason = any (p_reasons)) is not true then
    raise exception using errcode = 'P0001', message = 'INVALID_CURRENCY_REASON', hint = 'INVALID_REQUEST';
  end if;
  if (p_amount >= 0) is not true then
    raise exception using errcode = 'P0001', message = 'INVALID_AMOUNT', hint = 'INVALID_REQUEST';
  end if;
  select g.run_id, case p_currency when 'gold' then g.current_gold else g.current_ether end into run_id, balance
    from public.game_saves g where g.player_id = p_user for update;
  if run_id is null then
    raise exception using errcode = 'P0001', message = 'CURRENCY_NOT_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
end $$;

-- 회차 통계에 더하고 더하기 전 값을 돌려준다. bigint 상한에서 멈춘다.
create function public._currency_add_statistic(p_run_id uuid, p_key text, p_amount bigint) returns bigint
language plpgsql set search_path = '' as $$
declare
  v_before bigint;
begin
  select coalesce((r.run_statistics ->> p_key)::bigint, 0) into v_before
    from public.game_runs r where r.run_id = p_run_id for update;
  update public.game_runs r
    set run_statistics = r.run_statistics || jsonb_build_object(p_key, least(v_before::numeric + p_amount, 9223372036854775807))
    where r.run_id = p_run_id;
  return v_before;
end $$;

create function public._currency_earn(p_user uuid, p_currency text, p_amount bigint, p_reason text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_sale_reasons constant text[] := array['equipment_sale', 'auto_sale', 'bulk_sale'];
  v_run_id uuid;
  v_previous bigint;
  v_actual bigint;
  v_is_first_sale_ether boolean := false;
begin
  select l.run_id, l.balance into v_run_id, v_previous
    from public._currency_lock(p_user, p_currency, p_amount, p_reason, v_sale_reasons || array['initial_reward',
      'great_success_refund', 'relic_refund', 'relic_effect', 'synergy_effect', 'emergency_recovery']) l;
  -- 상한을 넘는 양은 소멸하고 통계에도 넣지 않는다.
  v_actual := least(p_amount, (public._currency_config(v_run_id) ->> ('max_' || p_currency))::bigint - v_previous);

  update public.game_saves g set
    current_gold = case p_currency when 'gold' then v_previous + v_actual else g.current_gold end,
    current_ether = case p_currency when 'ether' then v_previous + v_actual else g.current_ether end
    where g.player_id = p_user;
  perform public._currency_add_statistic(v_run_id, 'run_' || p_currency || '_earned', v_actual);
  if p_currency = 'ether' and p_reason = any (v_sale_reasons) then
    v_is_first_sale_ether := public._currency_add_statistic(v_run_id, 'run_sale_ether_earned', v_actual) = 0 and v_actual > 0;
  end if;

  return jsonb_build_object('currency', p_currency, 'reason', p_reason, 'requested', p_amount, 'actual', v_actual,
    'overflow', p_amount - v_actual, 'previous', v_previous, 'current', v_previous + v_actual,
    'is_first_sale_ether', v_is_first_sale_ether);
end $$;

create function public._currency_spend(p_user uuid, p_currency text, p_amount bigint, p_reason text) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid;
  v_previous bigint;
begin
  select l.run_id, l.balance into v_run_id, v_previous
    from public._currency_lock(p_user, p_currency, p_amount, p_reason, array['enhancement_cost', 'relic_purchase', 'shop_refresh']) l;
  if v_previous < p_amount then
    raise exception using errcode = 'P0001', message = 'INSUFFICIENT_' || upper(p_currency);
  end if;

  update public.game_saves g set
    current_gold = case p_currency when 'gold' then v_previous - p_amount else g.current_gold end,
    current_ether = case p_currency when 'ether' then v_previous - p_amount else g.current_ether end
    where g.player_id = p_user;
  perform public._currency_add_statistic(v_run_id, 'run_' || p_currency || '_spent', p_amount);

  return jsonb_build_object('currency', p_currency, 'reason', p_reason, 'requested', p_amount, 'actual', p_amount,
    'overflow', 0, 'previous', v_previous, 'current', v_previous - p_amount);
end $$;

-- 누적 통계는 회차별 기록을 한 번씩 더해 구한다. 따로 저장하지 않으므로 회차를 끝낼 때 다시 더하지 않는다.
create function public._currency_snapshot(p_user uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_snapshot jsonb;
begin
  select jsonb_build_object(
      'gold', g.current_gold, 'ether', g.current_ether,
      'run_initial_gold', coalesce((r.run_statistics ->> 'run_initial_gold')::bigint, 0),
      'run_initial_ether', coalesce((r.run_statistics ->> 'run_initial_ether')::bigint, 0),
      'run_stats', jsonb_build_object(
        'gold_earned', coalesce((r.run_statistics ->> 'run_gold_earned')::bigint, 0),
        'gold_spent', coalesce((r.run_statistics ->> 'run_gold_spent')::bigint, 0),
        'ether_earned', coalesce((r.run_statistics ->> 'run_ether_earned')::bigint, 0),
        'ether_spent', coalesce((r.run_statistics ->> 'run_ether_spent')::bigint, 0),
        'sale_ether_earned', coalesce((r.run_statistics ->> 'run_sale_ether_earned')::bigint, 0)),
      'lifetime_stats', (
        select jsonb_build_object(
            'gold_earned', least(coalesce(sum((a.run_statistics ->> 'run_gold_earned')::numeric), 0), 9223372036854775807),
            'gold_spent', least(coalesce(sum((a.run_statistics ->> 'run_gold_spent')::numeric), 0), 9223372036854775807),
            'ether_earned', least(coalesce(sum((a.run_statistics ->> 'run_ether_earned')::numeric), 0), 9223372036854775807),
            'ether_spent', least(coalesce(sum((a.run_statistics ->> 'run_ether_spent')::numeric), 0), 9223372036854775807))
          from public.game_runs a where a.player_id = p_user))
    into v_snapshot
    from public.game_saves g join public.game_runs r on r.run_id = g.run_id
    where g.player_id = p_user;
  if v_snapshot is null then
    raise exception using errcode = 'P0001', message = 'CURRENCY_NOT_INITIALIZED', hint = 'INVALID_GAME_STATE';
  end if;
  return v_snapshot;
end $$;

-- start_game이 새 회차와 현재 저장을 만든 뒤 부른다. 보너스는 도감 성장값(CDX-09)이다.
create function public._currency_init_run(p_user uuid, p_gold_bonus bigint default 0, p_ether_bonus integer default 0) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_run_id uuid := public._run_assert_in_progress(p_user);
  v_config jsonb := public._currency_config(v_run_id);
  v_gold bigint := least((v_config ->> 'max_gold')::bigint, (v_config ->> 'initial_gold')::bigint + p_gold_bonus);
  v_ether bigint := least((v_config ->> 'max_ether')::bigint, (v_config ->> 'initial_ether')::bigint + p_ether_bonus);
begin
  if exists (select 1 from public.game_runs r where r.run_id = v_run_id and r.run_statistics @> '{"is_initial_reward_granted": true}') then
    raise exception using errcode = 'P0001', message = 'INITIAL_REWARD_ALREADY_GRANTED', hint = 'INVALID_GAME_STATE';
  end if;

  update public.game_saves g set current_gold = 0, current_ether = 0 where g.player_id = p_user;
  update public.game_runs r set run_statistics = r.run_statistics || jsonb_build_object(
      'run_initial_gold', v_gold, 'run_initial_ether', v_ether, 'is_initial_reward_granted', true,
      'run_gold_earned', 0, 'run_gold_spent', 0, 'run_ether_earned', 0, 'run_ether_spent', 0, 'run_sale_ether_earned', 0)
    where r.run_id = v_run_id;
  perform public._currency_earn(p_user, 'gold', v_gold, 'initial_reward');
  perform public._currency_earn(p_user, 'ether', v_ether, 'initial_reward');
  return public._currency_snapshot(p_user);
end $$;

do $$
declare
  v_function regprocedure;
begin
  for v_function in select p.oid from pg_catalog.pg_proc p
    where p.pronamespace = 'public'::regnamespace and p.proname like '\_currency\_%' loop
    execute format('revoke all on function %s from public, anon, authenticated', v_function);
  end loop;
end $$;
