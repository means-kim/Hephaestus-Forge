-- 임시 계정과 회차를 포함해 마지막 예외로 전부 되돌린다.
do $test$
declare
  u uuid := gen_random_uuid();
  r uuid;
  v jsonb;
  early jsonb := '{"tutorial":{"completed":[],"pending":["T04","T05"],"skipped":false}}';
begin
  insert into auth.users (id,email) values (u,'tutorial-rollback@hephaestus.invalid');
  insert into public.profiles (player_id,login_id) values (u,'Rollback1');
  insert into public.player_progress (player_id) values (u) on conflict (player_id) do update set tutorial_state = '{}';
  insert into public.player_statistics (player_id) values (u) on conflict do nothing;
  v := public._handle_start_game(u,null,jsonb_build_object('execution_id',gen_random_uuid()));
  r := v #>> '{result,run,run_id}';
  begin
    perform public._handle_update_play_state(u,r,early);
    raise exception 'FAIL EARLY';
  exception when raise_exception then if sqlerrm <> 'INVALID_GAME_STATE' then raise; end if;
  end;
  -- 시험 준비용 최초 성공. 실제 게임에서는 강화 RPC가 기록한다.
  update public.player_progress set tutorial_state = '{"completed":["T01"],"other":1}' where player_id = u;
  begin
    perform public._handle_update_play_state(u,r,jsonb_set(early,'{tutorial,completed}','["T01"]'));
    raise exception 'FAIL T01';
  exception when raise_exception then if sqlerrm <> 'INVALID_REQUEST' then raise; end if;
  end;
  perform public._handle_update_play_state(u,r,early);
  perform public._handle_update_play_state(u,r,'{"tutorial":{"completed":["T04"],"pending":[],"skipped":false}}');
  perform public._handle_update_play_state(u,r,early);
  if public._run_state(u) -> 'tutorial' is distinct from
    '{"first_completed":true,"completed":["T04"],"pending":["T05"],"skipped":false}'::jsonb then raise exception 'FAIL MERGE'; end if;
  perform public._handle_update_play_state(u,r,jsonb_set(early,'{tutorial,skipped}','true'));
  perform public._handle_update_play_state(u,r,early);
  if public._tutorial_history(u) is distinct from
    '{"first_completed":true,"completed":["T04"],"pending":[],"skipped":true}'::jsonb then raise exception 'FAIL SKIP'; end if;
  if (select tutorial_state ->> 'other' from public.player_progress where player_id = u) is distinct from '1' then raise exception 'FAIL OTHER'; end if;
  if (select tutorial_state -> 'completed' from public.player_progress where player_id = u)
    is distinct from '["T01","T04"]'::jsonb then raise exception 'FAIL COMPLETED'; end if;
  raise exception 'TUTORIAL_OK rollback';
end $test$;
