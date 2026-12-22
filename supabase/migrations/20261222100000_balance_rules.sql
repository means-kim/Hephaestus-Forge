-- CORE-06: 회차 버전의 기획 데이터를 한 번에 읽는다.
--
-- 첫 출시 전까지 각 기능은 balance_version_id '0.1.0'에 자기 규칙을 추가한다.
-- 출시 뒤에는 기존 버전을 고치지 않고 새 버전을 만든다. 진행 중인 회차가 시작 때의 규칙을 쓰기 때문이다.

insert into public.balance_versions (balance_version_id, change_reason, is_active) values ('0.1.0', '첫 개발 버전', true);

-- 게임 진행 원문 §8.1의 대장간 8단계
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'game_start', 'forge_stage', s.stage, jsonb_build_object('required_level', s.required_level)
  from (values (1, 0), (2, 5), (3, 15), (4, 30), (5, 50), (6, 75), (7, 99), (8, 100)) s (stage, required_level);

-- 테이블을 직접 조회하면 행 수 제한에 걸릴 수 있어 배열 하나로 돌려준다.
-- security invoker라서 활성 버전과 내 회차의 버전만 보인다. 볼 수 없는 버전은 빈 배열이다.
create function public.get_balance_rules(p_balance_version_id text) returns jsonb
language sql stable security invoker set search_path = '' as $$
  select coalesce(jsonb_agg(jsonb_build_object('system_type', b.system_type, 'content_id', b.content_id,
      'rule_level', b.rule_level, 'rule_data', b.rule_data) order by b.system_type, b.content_id, b.rule_level), '[]')
    from public.balance_rules b where b.balance_version_id = p_balance_version_id;
$$;
revoke all on function public.get_balance_rules(text) from public, anon, authenticated;
grant execute on function public.get_balance_rules(text) to authenticated;
