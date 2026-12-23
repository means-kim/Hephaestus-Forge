-- 임시 계정에서 이동·교환을 검사하고 마지막 예외로 모두 되돌린다.
do $test$
declare
  u uuid := gen_random_uuid();
  r uuid;
  v jsonb;
  initial jsonb;
begin
  insert into auth.users (id,email) values (u,'relic-move-rollback@hephaestus.invalid');
  insert into public.profiles (player_id,login_id) values (u,'Rollback1');
  insert into public.player_progress (player_id,tutorial_state) values (u,'{"completed":["T01"]}')
    on conflict (player_id) do update set tutorial_state = excluded.tutorial_state;
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  v := public._handle_start_game(u,null,jsonb_build_object('execution_id',gen_random_uuid()));
  r := v #>> '{result,run,run_id}';
  perform public._relic_equip(u,'R02',0,1);
  perform public._relic_equip(u,'R15',1,4);
  perform public._relic_equip(u,'R03',4,1);
  initial := public._enhance_state(u);
  v := public._handle_move_relic(u,r,'{"from_slot":1,"to_slot":3}');
  if v #> '{state_changes,enhance}' is distinct from public._enhance_state(u)
     or v #> '{state_changes,enhance,preview,cost}' is not distinct from initial #> '{preview,cost}'
     or v #>> '{result,is_swapped}' is distinct from 'false' then raise exception 'FAIL MOVE %',v; end if;
  v := public._handle_move_relic(u,r,'{"from_slot":3,"to_slot":4}');
  if v #> '{state_changes,enhance}' is distinct from public._enhance_state(u)
     or v #>> '{result,is_swapped}' is distinct from 'true' then raise exception 'FAIL SWAP %',v; end if;
  raise exception 'RELIC_PREVIEW_OK rollback';
end $test$;
