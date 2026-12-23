-- SAV-07. 빈 PGlite에서 CaseCheck/auth.sql → 마이그레이션 → CaseCheck/player.sql 후 실행한다.
-- 모든 검사는 오류로 롤백한다. FAIL PARTIAL이면 필수 콤보 규칙 없이 기존 회차를 교체한 것이다.
do $test$
declare
  u uuid := auth.uid();
  s uuid := (auth.jwt()->>'session_id')::uuid;
  payload jsonb := jsonb_build_object('execution_id',gen_random_uuid());
  reply jsonb;
  original public.game_saves;
  backup public.save_backups;
  run_before public.game_runs;
  version_a text;
  version_b text := gen_random_uuid()::text;
begin
  if not exists(select from auth.users where id=u and email='case01@example.invalid') then
    raise exception 'FAIL LOCAL FIXTURE';
  end if;
  reply := public.start_game(gen_random_uuid(),null,s,null,payload);
  version_a := reply#>>'{result,run,balance_version_id}';
  if version_a is null then raise exception 'FAIL START'; end if;
  reply := public.load_game(gen_random_uuid(),null,s,null,payload||'{"mode":"sync"}');
  if reply->>'success' is distinct from 'true' then raise exception 'FAIL SYNC'; end if;
  select * into strict original from public.game_saves where player_id=u;
  select * into strict backup from public.save_backups where player_id=u;
  select * into strict run_before from public.game_runs where run_id=original.run_id;

  -- 기존 회차와 호환되지 않는 빈 버전, 이어서 필수 규칙 한 종류만 빠진 버전을 활성화한다.
  update public.balance_versions set is_active=false where is_active;
  insert into public.balance_versions(balance_version_id,change_reason,is_active)
    values(version_b,'local incomplete rules',true);
  for step in 1..2 loop
    if step=2 then
      insert into public.balance_rules(balance_version_id,system_type,content_id,rule_level,rule_data)
        select version_b,system_type,content_id,rule_level,rule_data from public.balance_rules
        where balance_version_id=version_a and (system_type,content_id)<>('enhancement','enhance_combo_tiers');
    end if;
    reply := public.start_game(gen_random_uuid(),original.run_id,s,original.save_version,payload);
    if reply->>'success' is distinct from 'false'
      or (select g from public.game_saves g where player_id=u) is distinct from original
      or (select b from public.save_backups b where player_id=u) is distinct from backup
      or (select r from public.game_runs r where run_id=original.run_id) is distinct from run_before then
      raise exception 'FAIL %: success %, version %, run changed %',
        case when step=1 then 'EMPTY' else 'PARTIAL' end, reply->>'success',reply->>'save_version',
        (select run_id<>original.run_id from public.game_saves where player_id=u);
    end if;
  end loop;
  raise exception 'VERSION_OK rollback';
end $test$;
