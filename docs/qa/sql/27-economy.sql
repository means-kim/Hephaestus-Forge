-- 골드 증감은 currency_logs에서만 합산한다. 판매 로그의 가격을 중복 합산하지 않는다.
, changes as (
    select cohort, c.change_type, count(*) as entries,
           sum(greatest(c.delta_amount,0)) as gained, sum(greatest(-c.delta_amount,0)) as spent,
           sum(c.lost_amount) as lost
    from eligible join public.currency_logs c using(run_id)
    where c.currency_type='gold' and c.event_source='server'
    group by cohort,c.change_type
), gold as (
    select cohort,sum(entries) as movements,sum(gained) as gained,sum(spent) as spent,sum(lost) as lost,
           jsonb_object_agg(change_type,jsonb_build_object('entries',entries,'gained',gained,'spent',spent)) as by_change
    from changes group by cohort
), sales as (
    select cohort,count(*) as items,count(*) filter (where is_batch) as batch_items,
           count(*) filter (where equipment_total_cost=0) as zero_cost_items,
           count(*) filter (where invested) as roi_items,
           sum(equipment_total_cost) filter (where invested) as cost,
           sum(gold_after-gold_before) filter (where invested) as proceeds
    from eligible join public.sale_logs s using(run_id)
    cross join lateral (select not is_batch and equipment_total_cost>0 as invested) i
    where s.event_source='server' group by cohort
), samples as (
    select cohort,count(*) as runs,count(distinct aid) as people from eligible group by cohort
)
select cohort,runs,people,coalesce(movements,0) as movements,gained,spent,lost,by_change,
       100*spent/nullif(gained,0) as spend_pct,coalesce(items,0) as items,
       coalesce(batch_items,0) as batch_items,coalesce(zero_cost_items,0) as zero_cost_items,
       coalesce(roi_items,0) as roi_items,cost,proceeds,100*(proceeds-cost)/nullif(cost,0) as roi_pct
from samples left join gold using(cohort) left join sales using(cohort);
