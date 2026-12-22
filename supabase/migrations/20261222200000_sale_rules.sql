-- SEL-01~03: 판매 규칙
--
-- 서버와 클라이언트는 base_sell_price와 base_ether_reward만 읽는다. 나머지 열은 밸런스 검토용 기록이다.
-- 누적 비용은 강화 비용표에서 가져온다. 강화 비용이나 배율을 바꾸면 이 표도 다시 계산해 넣는다.

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data) values ('0.1.0', 'sale', 'sell_config',
  '{"id": 1, "sale_duration": 0.2, "confirm_level": 50, "special_confirm_level": 99, "max_sell_level": 99, "max_sale_multiplier": 3.0,
    "max_bulk_sale_count": 5}');

-- 반환 배율 1.1과 구간 배율은 원문 §6.7 예시에 맞춘 임시값이다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  with examples (level, price) as (values (17, 650), (18, 750), (19, 900), (20, 1500), (21, 1550), (22, 1600), (23, 1700), (24, 1850), (25, 2100)),
  costs as (select b.rule_level as level, (b.rule_data ->> 'cumulative_cost')::bigint as cost, 1.1 as return_multiplier,
      case when b.rule_level < 5 then 1.0 when b.rule_level < 15 then 1.2 when b.rule_level < 30 then 1.5
        when b.rule_level < 50 then 2.0 when b.rule_level < 75 then 3.0 else 5.0 end as grade_multiplier
    from public.balance_rules b where b.balance_version_id = '0.1.0' and b.system_type = 'enhancement' and b.content_id = 'enhance_costs'),
  prices as (select c.*, coalesce(round(e.price / (c.cost * c.return_multiplier * c.grade_multiplier), 6), 1.0) as section_multiplier
    from costs c left join examples e using (level))
  -- 단계가 올라도 판매가가 내려가지 않게 이전 단계까지의 최댓값을 쓴다.
  select '0.1.0', 'sale', 'sell_price_table', p.level, jsonb_build_object('level', p.level, 'base_cumulative_cost', p.cost,
      'return_multiplier', p.return_multiplier, 'grade_multiplier', p.grade_multiplier, 'section_multiplier', p.section_multiplier,
      'base_sell_price', max(round(p.cost * p.return_multiplier * p.grade_multiplier * p.section_multiplier)::bigint) over (order by p.level),
      'base_ether_reward', case when p.level < 15 then 0 else 1 + (p.level - 15) / 5 end, 'is_placeholder', true)
    from prices p;
