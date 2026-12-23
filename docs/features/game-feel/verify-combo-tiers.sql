-- GF-07. 읽기 전용 대조. 정상 시 COMBO_TIERS_OK rollback으로 끝난다.
do $test$
declare
  ver text;
  minima integer[];
  actual jsonb;
  expected jsonb;
begin
  if not exists (select from public.balance_versions
      where balance_version_id='0.1.1' and previous_version_id='0.1.0' and is_active)
    or exists (select from public.balance_versions where balance_version_id='0.1.0' and is_active)
    then raise exception 'FAIL ACTIVE'; end if;

  foreach ver in array array['0.1.0','0.1.1'] loop
    minima := case when ver='0.1.0' then array[0,3,5,7,10] else array[0,1,5,10,20,30,50] end;
    select jsonb_agg(jsonb_build_array(i-1, jsonb_build_object('tier',i-1,'min_combo',minima[i],
      'is_placeholder',ver='0.1.0')) order by i) into expected from generate_subscripts(minima,1) i;
    select jsonb_agg(jsonb_build_array(rule_level,rule_data) order by rule_level) into actual
      from public.balance_rules where balance_version_id=ver and system_type='enhancement'
        and content_id='enhance_combo_tiers';
    if actual is distinct from expected then raise exception 'FAIL TIERS % %',ver,actual; end if;
  end loop;

  -- 양쪽에 한 번씩 같은 키와 값이 있어야 한다. 누락·추가·내용 변경을 모두 검사한다.
  if exists (
    select from public.balance_rules
    where balance_version_id in ('0.1.0','0.1.1')
      and (system_type,content_id) <> ('enhancement','enhance_combo_tiers')
    group by system_type,content_id,rule_level,rule_data having count(*)<>2
  ) then raise exception 'FAIL OTHER RULES'; end if;
  raise exception 'COMBO_TIERS_OK rollback';
end $test$;
