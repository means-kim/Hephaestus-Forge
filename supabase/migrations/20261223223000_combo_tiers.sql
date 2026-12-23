-- GF-07. 기존 회차의 0.1.0 규칙은 그대로 두고 새 게임의 표시 구간만 교체한다.
do $migration$
begin
  -- 다른 버전이 먼저 활성화됐다면 그 변경을 누락한 채 전환하지 않는다.
  perform 1 from public.balance_versions where balance_version_id = '0.1.0' and is_active for update;
  if not found then raise exception 'GF07_EXPECTED_ACTIVE_0.1.0'; end if;

  insert into public.balance_versions (balance_version_id, previous_version_id, change_reason, change_summary)
    values ('0.1.1', '0.1.0', 'GF-07 콤보 표시 구간 확정',
      '{"enhancement":{"enhance_combo_tiers":[0,1,5,10,20,30,50]}}');

  insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
    select '0.1.1', system_type, content_id, rule_level, rule_data
    from public.balance_rules
    where balance_version_id = '0.1.0'
      and (system_type, content_id) <> ('enhancement', 'enhance_combo_tiers');

  insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
    select '0.1.1', 'enhancement', 'enhance_combo_tiers', tier,
      jsonb_build_object('tier', tier, 'min_combo', min_combo, 'is_placeholder', false)
    from (values (0,0), (1,1), (2,5), (3,10), (4,20), (5,30), (6,50)) as t(tier, min_combo);

  update public.balance_versions set is_active = false where balance_version_id = '0.1.0';
  update public.balance_versions set is_active = true where balance_version_id = '0.1.1';
end $migration$;
