-- ANA-31. 사용자 승인 전에는 적용하지 않는다. 일정 입력과 예약은 별도 관리자 작업이다.
-- 테스트 회차별 실제 종료 시각을 쓴다. 종료가 미정인 기간도 중복 판정에는 포함한다.
create table public.analytics_test_periods (
  test_round integer primary key,
  starts_at timestamptz not null check (isfinite(starts_at)),
  ended_at timestamptz check (isfinite(ended_at) and ended_at > starts_at)
);
create table public.analytics_retention_counts (
  test_round integer not null references public.analytics_test_periods,
  log_type text not null,
  deleted_count bigint not null check (deleted_count > 0),
  primary key (test_round, log_type)
);
alter table public.analytics_test_periods enable row level security;
alter table public.analytics_retention_counts enable row level security;
revoke all on public.analytics_test_periods, public.analytics_retention_counts from public, anon, authenticated;

-- 초기화로 game_runs가 없어져도 명시된 테스트 번호는 원본과 함께 만료된다.
-- 클라이언트 값은 쓰지 않는다. 유추한 번호는 저장하지 않아 일정 정정과 중복을 매번 반영한다.
create function public._log_retention_round() returns trigger
language plpgsql security definer set search_path = '' as $$
begin
  new.retention_round := (select r.test_round from public.game_runs r where r.run_id = new.run_id);
  return new;
end $$;
revoke all on function public._log_retention_round() from public, anon, authenticated;

do $$
declare t text;
begin
  foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs',
    'game_events','network_logs','error_logs'] loop
    execute format('alter table public.%I add retention_round integer', t);
    execute format('update public.%I l set retention_round = r.test_round from public.game_runs r
      where l.run_id = r.run_id and r.test_round is not null', t);
    execute format('create trigger log_retention_round before insert on public.%I
      for each row execute function public._log_retention_round()', t);
  end loop;
end $$;

-- 기존 회차의 테스트 번호를 운영자가 뒤늦게 지정하거나 정정한 경우도 반영한다.
create function public._sync_retention_round() returns trigger
language plpgsql security definer set search_path = '' as $$
declare t text;
begin
  foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs',
    'game_events','network_logs','error_logs'] loop
    execute format('update public.%I set retention_round = $1 where run_id = $2', t)
      using new.test_round, new.run_id;
  end loop;
  return null;
end $$;
revoke all on function public._sync_retention_round() from public, anon, authenticated;
create trigger sync_retention_round after update of test_round on public.game_runs
  for each row when (old.test_round is distinct from new.test_round)
  execute function public._sync_retention_round();

-- 원본 7종과 건수 누적은 한 거래다. 실패 시 다음 실행에서 전체 만료분을 다시 처리한다.
create function public._purge_expired_analytics(p_as_of timestamptz default statement_timestamp()) returns bigint
language plpgsql security definer set search_path = '' as $$
declare
  t text;
  n bigint;
  total bigint := 0;
begin
  if p_as_of is null or not isfinite(p_as_of) or p_as_of > statement_timestamp() then
    raise exception 'INVALID_RETENTION_TIME';
  end if;
  lock table public.analytics_test_periods in share mode;
  if not exists (select from public.analytics_test_periods where ended_at <= p_as_of - interval '720 hours') then
    return 0;
  end if;
  foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs',
    'game_events','network_logs','error_logs'] loop
    -- 명시된 번호는 일치하는 일정만 쓴다. 없는 경우에만 발생 시각으로 추정한다.
    -- 아직 안 끝난 기간까지 전부 대조한 뒤 유일한 기간인지 판단한다. 경계가 겹치면 보류한다.
    execute format($purge$
      with removed as (
        delete from public.%I l using public.analytics_test_periods p
        where p.ended_at <= $1 - interval '720 hours'
          and p.test_round = coalesce(l.retention_round, (
            select min(w.test_round) from public.analytics_test_periods w
            where l.occurred_at >= w.starts_at and (w.ended_at is null or l.occurred_at <= w.ended_at)
            having count(*) = 1
          ))
        returning p.test_round
      ), counts as (
        select test_round, count(*) as n from removed group by test_round
      ), recorded as (
        insert into public.analytics_retention_counts as a(test_round, log_type, deleted_count)
        select test_round, $2, n from counts
        on conflict (test_round, log_type) do update set deleted_count = a.deleted_count + excluded.deleted_count
      )
      select coalesce(sum(n), 0) from counts
    $purge$, t) into n using p_as_of, t;
    total := total + n;
  end loop;
  return total;
end $$;
revoke all on function public._purge_expired_analytics(timestamptz) from public, anon, authenticated;
