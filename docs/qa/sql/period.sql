-- 관찰 시작, 기준 시각, 테스트 종료. 종료 미정이면 기준 시각까지만 본다.
, period as (
    select $1::timestamptz as since, $2::timestamptz as as_of, $3::timestamptz as test_end,
           least($2::timestamptz, $3::timestamptz) as until_at
    where $2::timestamptz is not null
), scoped as (
    select r.*, case when ended_at <= until_at then status else 'in_progress' end as outcome
    from ranked r cross join period
    where started_at between since and until_at and sample <> 'developer'
)
