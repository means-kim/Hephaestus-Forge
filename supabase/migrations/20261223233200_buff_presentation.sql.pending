-- BUF-35. 계정과 회차는 update_play_state의 인증 세션과 진행 중인 저장에서만 정한다.
-- 일반·최종 획득을 끝까지 본 클라이언트가 5초 변경분에 해당 종류만 보낸다.
create function public._play_save_presentation(p_user uuid, p_state jsonb) returns void
language plpgsql set search_path = '' as $$
declare
  delta jsonb;
begin
  if jsonb_typeof(p_state) is distinct from 'object' then
    raise exception 'INVALID_REQUEST';
  end if;
  if exists (select 1 from jsonb_each(p_state) e
      where e.key not in ('buff_normal_seen', 'buff_special_seen') or jsonb_typeof(e.value) <> 'boolean') then
    raise exception 'INVALID_REQUEST';
  end if;
  select jsonb_object_agg(e.key, e.value) into delta from jsonb_each(p_state) e where e.value = 'true'::jsonb;
  if delta is null then
    return;
  end if;
  -- 도감 표지 등 다른 기록을 보존한다. 재전송은 갱신 시각도 바꾸지 않는다.
  insert into public.player_progress as p (player_id, presentation_state) values (p_user, delta)
    on conflict (player_id) do update
      set presentation_state = p.presentation_state || excluded.presentation_state, updated_at = now()
      where not p.presentation_state @> excluded.presentation_state;
end $$;

revoke all on function public._play_save_presentation(uuid, jsonb) from public, anon, authenticated;

-- 20261223220500의 기존 저장 분기 이후에만 추가한다.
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
  if nullif(p_payload -> 'shop', 'null') is not null then
    perform public._play_save_shop(p_player_id, p_run_id, p_payload -> 'shop');
  end if;
  if nullif(p_payload -> 'presentation_state', 'null') is not null then
    perform public._play_save_presentation(p_player_id, p_payload -> 'presentation_state');
  end if;
  return '{}';
end $$;

-- 20261223160000의 시작·이어하기 공통 조회에 두 키만 노출한다.
create or replace function public._run_state(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  select public._equipment_snapshot(p_user) || jsonb_build_object('currency', public._currency_snapshot(p_user), 'relics', public._relic_snapshot(p_user),
      'synergy', public._synergy_active(p_user), 'synergy_records', (
        select coalesce(jsonb_agg(jsonb_build_object('category', c.category, 'content_id', c.content_id, 'status', c.status, 'is_new', c.is_new)
            order by c.content_id), '[]')
          from public.codex_entries c where c.player_id = p_user and c.category = 'synergy'),
      'buffs', public._buff_snapshot(p_user), 'shop', public._shop_snapshot(p_user), 'codex', public._codex_snapshot(p_user),
      'presentation_state', jsonb_build_object(
        'buff_normal_seen', coalesce(p.presentation_state @> '{"buff_normal_seen":true}', false),
        'buff_special_seen', coalesce(p.presentation_state @> '{"buff_special_seen":true}', false)),
      'tutorial', public._tutorial_history(p_user), 'enhance', public._enhance_state(p_user),
      'run', jsonb_build_object('highest_level', g.highest_level, 'forge_stage', g.forge_stage))
    from public.game_saves g left join public.player_progress p on p.player_id = g.player_id where g.player_id = p_user;
$$;
