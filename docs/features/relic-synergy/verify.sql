do $$
declare
  u uuid;
  run_key uuid := gen_random_uuid();
  old_id uuid;
  weapon uuid;
  ctx jsonb;
  res jsonb;
  act jsonb;
  before_state jsonb;
  last_order bigint;
  rejected boolean := false;
  candidate text;
begin
  -- 시너지 기록과 진행 회차가 없는 시험 프로필을 사용한다.
  select p.player_id into u from public.profiles p
    where not exists (select from public.game_saves s where s.player_id=p.player_id)
      and not exists (select from public.game_runs r where r.player_id=p.player_id and r.status='in_progress')
      and not exists (select from public.codex_entries c where c.player_id=p.player_id and c.category='synergy')
    limit 1 for update skip locked;
  if u is null then raise exception 'NEED_UNUSED_TEST_PROFILE'; end if;
  insert into public.game_versions(version_id,schema_version,description) values (run_key::text,1,'synergy test');
  insert into public.game_runs(player_id,run_id,game_version_id,balance_version_id,initial_state,is_test)
    values (u,run_key,run_key::text,'0.1.0','{}',true);
  insert into public.game_saves(player_id,run_id,schema_version,game_state,current_gold,current_ether,
    current_level,highest_level,equipment_state,shop_state) values(u,run_key,1,'playing',1000,10,0,0,'{}','{}');
  perform public._equipment_create(u);
  select (equipment_state->>'instance_id')::uuid into old_id from public.game_saves where player_id=u;
  perform public._synergy_init_run(u);
  if (select count(*) from public.balance_rules where balance_version_id='0.1.0' and system_type='synergy') <> 21
    or exists (select from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
      and (left(p.proname,9)='_synergy_' or p.proname='_relic_modifiers')
      and (has_function_privilege('anon',p.oid,'execute') or has_function_privilege('authenticated',p.oid,'execute')))
    then raise exception 'rules or grants'; end if;

  -- 발견, 이중 완성, 위치 교환, 해제, 재활성, 이전 회차 등록.
  perform public._relic_equip(u,'R01',null,1);
  act := public._synergy_record(u,'R01','{}');
  if act->'discovered' is distinct from '["S01","S06"]'::jsonb then raise exception 'discover %',act; end if;
  perform public._relic_equip(u,'R07',null,1);
  perform public._relic_equip(u,'R11',null,4);
  perform public._relic_equip(u,'R18',null,8);
  if public._synergy_active(u)->'active_ids' is distinct from '[]'::jsonb then raise exception 'partial'; end if;
  perform public._relic_equip(u,'R06',null,1);
  act := public._synergy_record(u,'R06','{}');
  if not act @> '{"is_dual":true,"activated":[{"synergy_id":"S01","tier":"first_completion"},{"synergy_id":"S03","tier":"first_completion"}]}'
    then raise exception 'dual %',act; end if;
  perform public._handle_move_relic(u,run_key,'{"from_slot":0,"to_slot":1}');
  act := public._synergy_record(u,'R06',array['S01','S03']);
  if act->'activated' is distinct from '[]'::jsonb then raise exception 'replay'; end if;
  perform public._relic_remove(u,4,'replace');
  perform public._relic_equip(u,'R15',4,4);
  act := public._synergy_record(u,'R15',array['S01','S03']);
  if act->'deactivated' is distinct from '["S01","S03"]'::jsonb then raise exception 'lost'; end if;
  perform public._relic_remove(u,4,'replace');
  perform public._relic_equip(u,'R06',4,1);
  act := public._synergy_record(u,'R06','{}');
  if not act @> '{"activated":[{"synergy_id":"S03","tier":"reactivated_this_run"}]}' then raise exception 'reactivation'; end if;
  update public.game_runs set run_statistics='{}' where run_id=run_key;
  act := public._synergy_record(u,'R06','{}');
  if not act @> '{"activated":[{"synergy_id":"S01","tier":"completed_before"}]}' then raise exception 'previous run'; end if;

  -- REL-13: 보정이 중복되지 않으며 미리보기는 저장을 변경하지 않는다.
  act := public._relic_modifiers(u,'enhance');
  if not act @> '{"success_add":0.05,"synergy":{"active_ids":["S01","S03"]}}'
    or public._relic_modifiers(u,'equipment_create') <> '{"initial_level_bonus":0}'::jsonb
    then raise exception 'split %',act; end if;
  ctx := jsonb_build_object('synergy',act->'synergy','combo_before',7,'cost',100,
    'result','destroy','protection',public._relic_protect(u,'break',old_id,50,false));
  select to_jsonb(s) into before_state from public.game_saves s where player_id=u;
  act := public._synergy_apply(u,'pre_roll',ctx);
  if not act @> '{"success_add":0.10,"max_success_rate_override":0.98}'
    or before_state is distinct from (select to_jsonb(s) from public.game_saves s where player_id=u)
    then raise exception 'preview %',act; end if;
  act := public._synergy_apply(u,'pre_roll',ctx || '{"is_final":true}'::jsonb);
  res := public._synergy_apply(u,'resolve',ctx || '{"is_final":true}'::jsonb);
  if not act @> '{"success_add":0.10,"max_success_rate_override":null,"break_add":0}'
    or res->'grant_ids' is distinct from '[]'::jsonb or res->>'preserve_protection'<>'false'
    then raise exception 'final protection'; end if;

  -- S03 추첨과 무관하게 SB02를 지급한다. 마지막 사용은 별도 고정 입력으로 재현한다.
  for i in 1..4 loop perform public._relic_after_action(u,'enhance',ctx); end loop;
  res := public._synergy_apply(u,'resolve',ctx);
  if not res @> '{"combo_after":7,"grant_ids":["SB02"]}' then raise exception 'S03 %',res; end if;
  perform public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res));
  act := public._relic_after_action(u,'enhance',ctx || '{"preserve_protection":false}'::jsonb);
  if not act @> '{"removed":[{"relic_id":"R11"}]}' or public._synergy_active(u)->'active_ids' ? 'S03'
    then raise exception 'shield %',act; end if;
  ctx := jsonb_build_object('synergy',public._synergy_active(u),'cost',100);
  if not public._synergy_apply(u,'pre_roll',ctx) @> '{"is_free":true,"use_effects":["SB02"]}'
    or not public._synergy_apply(u,'pre_roll',ctx || '{"has_r12":true}'::jsonb) @> '{"is_free":false}'
    or not public._synergy_apply(u,'pre_roll',ctx || '{"cost":0}'::jsonb) @> '{"is_free":false}'
    then raise exception 'free priority'; end if;

  -- 증폭된 유물과 별도 시너지, R12·SB02·R08 동시 보유.
  perform public._relic_reset_run(u);
  foreach candidate in array array['R06','R07','R01','R15','R12'] loop
    perform public._relic_equip(u,candidate,null,1);
  end loop;
  act := public._relic_modifiers(u,'enhance');
  if not act @> '{"success_add":0.0875}'
    or not public._synergy_apply(u,'pre_roll',jsonb_build_object('synergy',act->'synergy')) @> '{"success_add":0.1}'
    then raise exception 'amplification %',act; end if;
  for i in 1..2 loop
    perform public._relic_after_action(u,'enhance','{"paid_gold":5,"result":"success"}');
  end loop;
  perform public._relic_remove(u,0,'replace');
  perform public._relic_equip(u,'R08',0,1);
  act := public._relic_modifiers(u,'enhance');
  if act->'free_sources' is distinct from '["R12","R08"]'::jsonb
    or not public._synergy_apply(u,'pre_roll',jsonb_build_object('synergy',act->'synergy','has_r12',true,'cost',5))
      @> '{"is_free":false}' then raise exception 'R12 and R08 %',act; end if;

  -- S04와 S06, R16/B08 및 R19 예외.
  perform public._relic_reset_run(u);
  foreach candidate in array array['R01','R05','R07','R16','R20'] loop
    perform public._relic_equip(u,candidate,null,1);
  end loop;
  ctx := jsonb_build_object('synergy',public._synergy_active(u),'combo_before',29,'result','slip','cost',100,'has_r12',true);
  if not public._synergy_apply(u,'pre_roll',ctx) @> '{"success_add":0.15}' then raise exception 'combo cap'; end if;
  res := public._synergy_apply(u,'resolve',ctx);
  if not res @> '{"combo_after":29,"drop_prevented":true,"grant_ids":["SB03"]}'
    or not public._synergy_apply(u,'resolve',ctx || '{"result":"failure"}'::jsonb) @> '{"combo_after":14}'
    then raise exception 'S04 S06 %',res; end if;
  foreach candidate in array array['R16','B08'] loop
    act := public._synergy_apply(u,'resolve',ctx || jsonb_build_object('drop_source',candidate));
    if act->'grant_ids' is distinct from '[]'::jsonb or act->>'combo_after'<>'29' then raise exception 'source %',candidate; end if;
  end loop;
  act := public._synergy_apply(u,'resolve',ctx || '{"result":"destroy","protection":{"protected":true,"type":"replace_drop","relic_id":"R19"}}'::jsonb);
  if not act @> '{"drop_prevented":false,"combo_after":0}' then raise exception 'R19'; end if;
  perform public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res));

  -- 연속 대성공에서 기존 SB01은 소비하고 새 순번으로 한 번만 지급한다.
  perform public._relic_reset_run(u);
  foreach candidate in array array['R04','R10','R17','R08','R14'] loop
    perform public._relic_equip(u,candidate,null,1);
  end loop;
  for i in 1..2 loop
    ctx := jsonb_build_object('synergy',public._synergy_active(u),'result','great_success',
      'cost',100,'has_r12',true,'b05_available',true);
    act := public._synergy_apply(u,'pre_roll',ctx);
    if not act @> '{"break_add":0.1,"success_add":0}' then raise exception 'S02 S05 %',act; end if;
    if i=1 and (act->>'great_success_add')::numeric is distinct from 0.15 then raise exception 'bonus'; end if;
    res := public._synergy_apply(u,'resolve',ctx);
    act := public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res));
    if i=2 and (act->'consumed' <> '["SB01"]'::jsonb or (act#>>'{granted,0,acquired_order}')::bigint<=last_order)
      then raise exception 'refresh %',act; end if;
    last_order := (act#>>'{granted,0,acquired_order}')::bigint;
  end loop;
  ctx := jsonb_build_object('synergy',public._synergy_active(u),'cost',100);
  act := public._synergy_apply(u,'pre_roll',ctx);
  if act->'use_effects' is distinct from '["SB01","SB02","SB03"]'::jsonb
    or not act @> '{"great_success_add":0.35,"success_add":0.10,"is_free":true}'
    then raise exception 'normal %',act; end if;
  if public._synergy_apply(u,'pre_roll',ctx || '{"b05_available":true,"has_r12":true}'::jsonb)->'use_effects'
      is distinct from '["SB01"]'::jsonb then raise exception 'B05'; end if;
  before_state := ctx#>'{synergy,pending}';
  perform public._synergy_init_run(u);
  if public._synergy_active(u)->'pending' is distinct from '[]'::jsonb then raise exception 'reset'; end if;

  -- 마지막 R08 사용으로 S05가 꺼져도 +45 장비의 SB04가 남는다.
  for i in 1..2 loop perform public._relic_after_action(u,'enhance','{"free_source":"R08","paid_gold":0}'); end loop;
  ctx := jsonb_build_object('synergy',public._synergy_active(u),'result','destroy','is_real_break',true,
    'level_before',90,'base_initial_level',public._equipment_initial_level(u),'cost',100);
  res := public._synergy_apply(u,'resolve',ctx);
  if not res @> '{"inherited_level":45,"grant_ids":["SB04"]}'
    or not public._synergy_apply(u,'resolve',ctx || '{"is_final":true,"level_before":99}'::jsonb)
       @> '{"inherited_level":49,"grant_ids":["SB04"]}'
    or not public._synergy_apply(u,'resolve',ctx || '{"level_before":2,"base_initial_level":8}'::jsonb)
       @> '{"inherited_level":8}'
    or not public._synergy_apply(u,'resolve',ctx || '{"is_real_break":false}'::jsonb)
       @> '{"inherited_level":null}' then raise exception 'inheritance %',res; end if;
  perform public._equipment_delete(u,array[old_id]);
  perform public._equipment_create(u,(res->>'inherited_level')::int);
  select (equipment_state->>'instance_id')::uuid into weapon from public.game_saves where player_id=u;
  begin
    perform public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res,'new_equipment_id',old_id));
  exception when sqlstate 'P0001' then rejected := sqlerrm='INVALID_EQUIPMENT';
  end;
  if not rejected then raise exception 'wrong weapon'; end if;
  perform public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res,'new_equipment_id',weapon));
  act := public._relic_after_action(u,'enhance','{"free_source":"R08","paid_gold":0,"result":"destroy","is_real_break":true}');
  if not act @> '{"removed":[{"relic_id":"R08"}]}' or public._synergy_active(u)->'active_ids' ? 'S05'
    then raise exception 'R08 %',act; end if;
  perform public._equipment_move(u,weapon,'storage',0);
  perform public._equipment_create(u);
  if public._synergy_active(u)->'pending' <> '[]'::jsonb then raise exception 'stored guarantee'; end if;
  perform public._equipment_move(u,weapon,'active',null);
  if not public._synergy_active(u) @> '{"pending":[{"effect_id":"SB04","remaining_uses":1}]}'
    then raise exception 'missing guarantee'; end if;

  -- 보장 우선순위 시험용으로 앞서 얻은 플레이어 효과 3종까지 함께 복원한다.
  update public.game_saves set pending_effects=before_state || pending_effects where player_id=u;
  ctx := jsonb_build_object('synergy',public._synergy_active(u),'cost',100,'b05_available',true,'result','great_success');
  act := public._synergy_apply(u,'pre_roll',ctx);
  if not act @> '{"is_guaranteed_great":true,"is_free":true}' or act->'use_effects' <> '["SB02","SB04"]'::jsonb
    then raise exception 'guarantee %',act; end if;
  act := public._synergy_apply(u,'pre_roll',ctx || '{"is_final":true}'::jsonb);
  if act->'use_effects' <> '[]'::jsonb or not act @> '{"is_guaranteed_great":false,"is_free":false,"break_add":0}'
    then raise exception 'final %',act; end if;
  res := public._synergy_apply(u,'resolve',ctx);
  act := public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res));
  if jsonb_array_length(act->'pending_effects')<>2 or not act @> '{"consumed":["SB04","SB02"],
      "pending_effects":[{"effect_id":"SB01"},{"effect_id":"SB03"}]}'
    then raise exception 'consumption %',act; end if;
  rejected := false;
  begin
    perform public._synergy_apply(u,'commit',ctx || jsonb_build_object('resolution',res));
  exception when sqlstate 'P0001' then rejected := sqlerrm='INVALID_GAME_STATE';
  end;
  if not rejected then raise exception 'stale consumption'; end if;
  -- SB04 귀속 해제는 해당 장비만 대상으로 한다. 종료 뒤 영구 기록은 유지한다.
  update public.game_saves set pending_effects=ctx#>'{synergy,pending}' where player_id=u;
  perform public._synergy_remove_equipment(u,old_id);
  if jsonb_array_length(public._synergy_active(u)->'pending')<>4 then raise exception 'other weapon'; end if;
  perform public._synergy_remove_equipment(u,weapon);
  if jsonb_array_length(public._synergy_active(u)->'pending')<>3 then raise exception 'expire'; end if;
  perform public._synergy_end_run(u);
  if public._synergy_active(u)->'pending' is distinct from '[]'::jsonb
    or not exists(select from public.codex_entries where player_id=u and content_id='S01' and status='registered')
    then raise exception 'end run'; end if;
  if (select save_version from public.game_saves where player_id=u) <> 1 then raise exception 'version'; end if;
  set constraints public.check_equipment immediate;
  raise exception 'SYNERGY_OK rollback';
end $$;
