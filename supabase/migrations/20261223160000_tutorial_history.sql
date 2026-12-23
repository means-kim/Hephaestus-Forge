-- T01은 강화 거래만 기록한다. 나머지 안내는 완료와 스킵이 되돌아가지 않게 병합한다.
create function public._tutorial_history(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  select jsonb_build_object(
    'first_completed', coalesce(tutorial_state -> 'completed' ? 'T01', false),
    'completed', coalesce(tutorial_state -> 'completed', '[]') - 'T01',
    'pending', coalesce(tutorial_state -> 'pending', '[]'),
    'skipped', coalesce(tutorial_state -> 'skipped', 'false'))
  from public.player_progress where player_id = p_user;
$$;

create function public._save_tutorial(p_user uuid, p_delta jsonb) returns void
language plpgsql set search_path = '' as $$
declare
  prior jsonb;
  done jsonb;
  waiting jsonb;
  skipped boolean;
begin
  if jsonb_typeof(p_delta) <> 'object' then raise exception 'INVALID_REQUEST'; end if;
  if p_delta - array['completed','pending','skipped'] <> '{}'
    or jsonb_typeof(p_delta -> 'completed') is distinct from 'array'
    or jsonb_typeof(p_delta -> 'pending') is distinct from 'array'
    or jsonb_typeof(p_delta -> 'skipped') is distinct from 'boolean' then
    raise exception 'INVALID_REQUEST';
  end if;
  if exists (select 1 from jsonb_array_elements((p_delta -> 'completed') || (p_delta -> 'pending')) e(id)
      where jsonb_typeof(id) <> 'string' or id #>> '{}' !~ '^T(0[2-9]|1[0-4])$') then
    raise exception 'INVALID_REQUEST';
  end if;
  select tutorial_state into prior from public.player_progress where player_id = p_user for update;
  if (prior -> 'completed' ? 'T01') is not true then raise exception 'INVALID_GAME_STATE'; end if;
  skipped := coalesce((prior ->> 'skipped')::boolean, false) or (p_delta ->> 'skipped')::boolean;
  select coalesce(jsonb_agg(distinct id order by id), '[]') into done
    from jsonb_array_elements_text(coalesce(prior -> 'completed','[]') || (p_delta -> 'completed')) e(id);
  select coalesce(jsonb_agg(distinct id order by id), '[]') into waiting
    from jsonb_array_elements_text(coalesce(prior -> 'pending','[]') || (p_delta -> 'pending')) e(id)
    where not skipped and not (done ? id);
  update public.player_progress set tutorial_state = tutorial_state || jsonb_build_object(
    'completed', done, 'pending', waiting, 'skipped', skipped)
    where player_id = p_user;
end $$;

revoke all on function public._tutorial_history(uuid), public._save_tutorial(uuid,jsonb) from public, anon, authenticated;

create or replace function public._run_state(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'relics', public._relic_snapshot(p_user),
      'synergy', public._synergy_active(p_user), 'synergy_records', (
        select coalesce(jsonb_agg(jsonb_build_object('category', c.category, 'content_id', c.content_id, 'status', c.status, 'is_new', c.is_new)
            order by c.content_id), '[]')
          from public.codex_entries c where c.player_id = p_user and c.category = 'synergy'),
      'buffs', public._buff_snapshot(p_user), 'shop', public._shop_snapshot(p_user), 'codex', public._codex_snapshot(p_user),
      'tutorial', public._tutorial_history(p_user), 'enhance', public._enhance_state(p_user),
      'run', jsonb_build_object('highest_level', g.highest_level, 'forge_stage', g.forge_stage))
    from public.game_saves g where g.player_id = p_user;
$$;

create or replace function public._handle_update_play_state(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
begin
  perform 1 from public.game_saves g where g.player_id = p_player_id for update;
  -- 이미 끝났거나 교체된 회차의 늦은 저장은 받지 않는다.
  if public._run_assert_in_progress(p_player_id) is distinct from p_run_id then
    raise exception 'INVALID_GAME_STATE';
  end if;
  if nullif(p_payload -> 'play_time', 'null') is not null then
    perform public._play_save_time(p_player_id, p_run_id, p_payload -> 'play_time');
  end if;
  if nullif(p_payload -> 'buff_timer', 'null') is not null then
    perform public._play_save_buff_timer(p_player_id, p_payload -> 'buff_timer');
  end if;
  if nullif(p_payload -> 'codex', 'null') is not null then
    perform public._play_save_codex(p_player_id, p_payload -> 'codex');
  end if;
  if nullif(p_payload -> 'tutorial', 'null') is not null then
    perform public._save_tutorial(p_player_id, p_payload -> 'tutorial');
  end if;
  return '{}';
end $$;
