do $$
declare
  u uuid;
  run_key uuid := gen_random_uuid();
  st jsonb;
  res jsonb;
  req jsonb;
  before_state jsonb;
  added text[];
  growth jsonb;
  snapshot jsonb;
begin
  -- 도감 기록과 진행 회차가 없는 시험 프로필을 사용한다.
  select p.player_id into u from public.profiles p
    where not exists (select from public.game_saves s where s.player_id=p.player_id)
      and not exists (select from public.game_runs r where r.player_id=p.player_id and r.status='in_progress')
      and not exists (select from public.codex_entries c where c.player_id=p.player_id)
    limit 1 for update skip locked;
  if u is null then raise exception 'NEED_UNUSED_TEST_PROFILE'; end if;
  insert into public.player_progress(player_id) values(u) on conflict do nothing;
  insert into public.game_versions(version_id,schema_version,description) values (run_key::text,1,'codex test');
  insert into public.game_runs(player_id,run_id,game_version_id,balance_version_id,initial_state,is_test)
    values (u,run_key,run_key::text,'0.1.0','{}',true);
  insert into public.game_saves(player_id,run_id,schema_version,game_state,current_gold,current_ether,
    current_level,highest_level,equipment_state,shop_state) values(u,run_key,1,'playing',1000,10,0,0,'{}','{}');
  perform public._equipment_create(u);
  perform public._enhance_init_run(u);

  if exists (select from pg_catalog.pg_proc p where p.pronamespace='public'::regnamespace
    and (left(p.proname,7)='_codex_' or p.proname in ('_shop_apply_codex_reward','_synergy_mark_codex_seen'))
    and (has_function_privilege('anon',p.oid,'execute') or has_function_privilege('authenticated',p.oid,'execute')))
    then raise exception 'GRANTS'; end if;
  if (select count(*) from pg_catalog.pg_class where relnamespace='public'::regnamespace
    and relname in ('codex_entries','player_progress') and relrowsecurity)<>2
    or has_table_privilege('authenticated','public.codex_entries','INSERT,UPDATE,DELETE')
    then raise exception 'RLS'; end if;
  if (select count(*) from public._codex_rules(u,'codex_items'))<>55 then raise exception 'CATALOG'; end if;

  -- 회차 최초 지급을 별도 하위 거래로 시험한 후 원복한다.
  begin
    res := public._codex_init_currency(u);
    if not res @> '{"gold":1000,"ether":0}' then raise exception 'BASE_BALANCE'; end if;
    raise exception 'UNDO_BASE';
  exception when raise_exception then if sqlerrm<>'UNDO_BASE' then raise; end if; end;

  added := public._codex_register_equipment(u,0,0,0,true);
  if added is distinct from array['EQ-001'] or not public._codex_growth(u) @> '{"gold_bonus":0}'
    then raise exception 'FIRST'; end if;
  if public._codex_register_equipment(u,13,0,26,false) is distinct from array['EQ-004','EQ-005','EQ-006']
    or public._codex_register_equipment(u,38,40,46,false) is distinct from array['EQ-010']
    then raise exception 'RANGE'; end if;
  if cardinality(public._codex_register_equipment(u,13,0,26,false))<>0
    or cardinality(public._codex_register_equipment(u,40,40,40,false))<>0
    then raise exception 'DUPLICATE_OR_INHERIT'; end if;
  perform public._codex_finalize(u,public._codex_register_equipment(u,0,0,100,false));
  if not public._codex_growth(u) @> '{"registered":21,"gold_bonus":2000}' then raise exception 'EQ_COMPLETE'; end if;

  res := public._shop_generate(u,'initial',true);
  if (select count(*) from public.codex_entries where player_id=u and category='relic')<>3
    or exists (select from public.codex_entries c where c.player_id=u and c.category='relic'
      and not (res->'slots') @> jsonb_build_array(jsonb_build_object('relic_id',c.content_id)))
    or not public._codex_growth(u) @> '{"registered":21,"rare_bonus":0,"legendary_bonus":0}'
    then raise exception 'DISCOVERY'; end if;
  perform public._shop_auto_refresh(u,true);
  if exists (select from jsonb_array_elements(res->'slots') x where not exists (
    select from public.codex_entries c where c.player_id=u and c.content_id=x->>'relic_id'))
    then raise exception 'LOST_DISCOVERY'; end if;

  added := public._codex_register_buffs(u,'[{"buff_id":"B01"},{"buff_id":"B02"}]',5);
  if added is distinct from array['B01','B02'] or not public._codex_growth(u) @> '{"buff_bonus":0.05}'
    then raise exception 'BUFF_GROUP'; end if;
  perform public._codex_apply_progress(u,array['B01'],'buff',true);
  if cardinality(public._codex_register_buffs(u,'[{"buff_id":"B01"}]',2))<>0 then raise exception 'DUPLICATE_BUFF'; end if;
  perform public._codex_register_buffs(u,'[{"buff_id":"B01"}]',5);
  if not exists (select from public.codex_entries where player_id=u and content_id='B01'
      and acquired_levels='[2,5]' and highest_level=5 and not is_new)
    or not exists (select from public.codex_entries where player_id=u and content_id='B02' and acquired_levels='[5]' and is_new)
    then raise exception 'LEVELS'; end if;
  begin
    perform public._codex_register_buffs(u,'[{"buff_id":"B03"},{"buff_id":"SB01"}]',1);
    raise exception 'INVALID_ACCEPTED';
  exception when raise_exception then if sqlerrm<>'INVALID_REQUEST' then raise; end if; end;
  if exists (select from public.codex_entries where player_id=u and content_id='B03') then raise exception 'PARTIAL_BUFF'; end if;

  -- 52종 시험 기록. 마지막 R07 구매 하나로 유물과 S01을 동시에 완성한다.
  perform public._codex_register_buffs(u,'[{"buff_id":"B03"},{"buff_id":"B04"},{"buff_id":"B05"},
    {"buff_id":"B06"},{"buff_id":"B07"}]',1);
  insert into public.codex_entries(player_id,category,content_id,status,is_new)
    select u,d->>'category',d->>'content_id','registered',true from public._codex_rules(u,'codex_items') d
      where d->>'category' in ('relic','synergy') and d->>'content_id' not in ('R07','S01')
    on conflict(player_id,content_id) do update set status='registered',is_new=true;
  perform public._relic_equip(u,'R01',0,1);
  perform public._relic_equip(u,'R06',1,1);
  select shop_state into st from public.game_saves where player_id=u;
  st := st || '{"products":[{"slot_index":0,"relic_id":"R07","is_locked":true,"is_purchased":false},
    {"slot_index":1,"relic_id":"R10","is_locked":false,"is_purchased":false},
    {"slot_index":2,"relic_id":"R19","is_locked":false,"is_purchased":false}]}'::jsonb;
  perform public._shop_store(u,st);
  perform public._codex_discover_relics(u);
  req := '{"shop_version":2,"slot_index":0,"relic_id":"R07"}';
  before_state := public._codex_snapshot(u);
  begin
    perform public._handle_purchase_relic(u,run_key,req);
    raise exception 'UNDO_PURCHASE';
  exception when raise_exception then if sqlerrm<>'UNDO_PURCHASE' then raise; end if; end;
  if before_state is distinct from public._codex_snapshot(u) or st is distinct from
    (select shop_state from public.game_saves where player_id=u) then raise exception 'PARTIAL_PURCHASE'; end if;
  res := public._handle_purchase_relic(u,run_key,req);
  if not res @> '{"result":{"codex_events":[{"registered_ids":["R07","S01"],"completed_categories":["relic","synergy"],
    "is_complete":false}]},"state_changes":{"currency":{"ether":9},"shop":{"free_refresh_remaining":1},
    "codex":{"growth":{"registered":54,"ether_bonus":8,"rare_bonus":0.10,"legendary_bonus":0.05}}}}'
    then raise exception 'DUAL %',res#>'{result,codex_events}'; end if;
  growth := public._codex_growth(u);
  update public.game_saves set highest_level=99,current_ether=0 where player_id=u;
  if public._shop_weights(public._shop_rules(u,'shop_probability_table'),(growth->>'rare_bonus')::numeric,
    (growth->>'legendary_bonus')::numeric) is distinct from '{"common":15,"rare":50,"legendary":35}'::jsonb
    then raise exception 'WEIGHTS'; end if;
  perform public._handle_refresh_shop(u,run_key,'{"shop_version":2}');
  if not public._shop_snapshot(u) @> '{"free_refresh_remaining":0,"spent_ether":1}' then raise exception 'FREE_FIRST'; end if;
  res := public._codex_finalize(u,public._codex_register_buffs(u,'[{"buff_id":"B08"}]',3));
  if not res @> '{"codex_events":[{"completed_categories":["buff"],"is_complete":true}],
    "codex":{"growth":{"registered":55,"gold_bonus":4000,"ether_bonus":8,"free_refresh_max":2,"buff_bonus":0.25}}}'
    then raise exception 'ALL'; end if;
  if not public._codex_finalize(u,'{}') @> '{"codex_events":[]}' or not public._shop_snapshot(u)
    @> '{"free_refresh_remaining":1,"free_refresh_granted_max":2}' then raise exception 'GRANTED_TWICE'; end if;
  perform public._codex_apply_progress(u,array['S01','R07'],'relic',true);
  if exists (select from public.codex_entries where player_id=u and content_id in ('S01','R07') and is_new)
    or not exists (select from public.codex_entries where player_id=u and content_id='B08' and is_new)
    then raise exception 'SEEN'; end if;
  snapshot := public._codex_snapshot(u);
  if not public._currency_snapshot(u) @> '{"gold":1000,"ether":0}' then raise exception 'RETROACTIVE'; end if;
  perform public._relic_reset_run(u);
  perform public._shop_generate(u,'initial',true);
  if snapshot is distinct from public._codex_snapshot(u) or not public._shop_snapshot(u) @> '{"free_refresh_remaining":2}'
    or not public._codex_init_currency(u) @> '{"gold":5000,"ether":8}' then raise exception 'NEXT_RUN'; end if;
  raise exception 'CODEX_OK rollback';
end $$;
