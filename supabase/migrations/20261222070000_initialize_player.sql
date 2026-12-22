-- CORE-02: 로그인 직후 한 번 호출한다. 빠진 기본 행만 만들고 활성 세션을 바꾼 뒤 영구 상태를 돌려준다.
-- 몇 번을 호출해도 기존 기록은 그대로이므로 processed_requests에 남기지 않는다.
create function public.initialize_player(p_request_id uuid) returns jsonb
language plpgsql security definer set search_path = '' as $$
declare
  v_player_id uuid := auth.uid();
  -- 로그인마다 새로 생기고 토큰을 갱신해도 유지되는 값이라 게임 세션 ID로 쓴다.
  v_session_id uuid := (auth.jwt() ->> 'session_id')::uuid;
  v_session_created timestamptz;
  v_active_created timestamptz;
  v_id text;
  v_login_id text;
begin
  select s.created_at into v_session_created from auth.sessions s
    where s.id = v_session_id and s.user_id = v_player_id;
  if p_request_id is null or v_session_created is null then
    return jsonb_build_object('success', false, 'request_id', p_request_id, 'save_version', null, 'result', null,
      'state_changes', '{}'::jsonb, 'error_code', case when p_request_id is null then 'INVALID_REQUEST' else 'AUTH_REQUIRED' end,
      'message', '다시 로그인해 주세요.');
  end if;

  -- 가입할 때 적은 표기를 쓰되, 인증 식별자와 다르면 식별자의 소문자 ID를 쓴다.
  select split_part(u.email, '@', 1), u.raw_user_meta_data ->> 'login_id' into v_id, v_login_id
    from auth.users u where u.id = v_player_id;
  if lower(v_login_id) is distinct from v_id then
    v_login_id := v_id;
  end if;

  insert into public.profiles (player_id, login_id) values (v_player_id, v_login_id) on conflict (player_id) do nothing;
  -- 같은 계정의 동시 요청을 차례로 처리한다.
  perform 1 from public.profiles p where p.player_id = v_player_id for update;
  insert into public.player_progress (player_id) values (v_player_id) on conflict do nothing;
  insert into public.player_statistics (player_id) values (v_player_id) on conflict do nothing;
  insert into public.analytics_preferences (player_id) values (v_player_id) on conflict do nothing;

  -- 더 나중에 로그인한 세션이 있으면 지금 세션은 교체된 것이다.
  select s.created_at into v_active_created from public.active_sessions a
    join auth.sessions s on s.id = a.session_id
    where a.player_id = v_player_id and a.session_id <> v_session_id;
  if v_active_created > v_session_created then
    return jsonb_build_object('success', false, 'request_id', p_request_id, 'save_version', null, 'result', null,
      'state_changes', '{}'::jsonb, 'error_code', 'SESSION_REPLACED', 'message', '다른 곳에서 로그인했습니다.');
  end if;

  insert into public.active_sessions as a (player_id, session_id) values (v_player_id, v_session_id)
    on conflict (player_id) do update set
      session_version = a.session_version + (a.session_id <> excluded.session_id)::int,
      created_at = case when a.session_id = excluded.session_id then a.created_at else now() end,
      session_id = excluded.session_id,
      last_active_at = now();
  update public.profiles set last_login_at = v_session_created where player_id = v_player_id;

  return jsonb_build_object(
    'success', true,
    'request_id', p_request_id,
    'save_version', (select g.save_version from public.game_saves g where g.player_id = v_player_id),
    'result', jsonb_build_object(
      'session_id', v_session_id,
      'has_save', exists (select 1 from public.game_saves g where g.player_id = v_player_id),
      'profile', (select jsonb_build_object('login_id', p.login_id, 'is_developer', p.is_developer)
        from public.profiles p where p.player_id = v_player_id),
      'analytics', (select jsonb_build_object('participation_status', x.participation_status, 'notice_version', x.notice_version)
        from public.analytics_preferences x where x.player_id = v_player_id),
      'progress', (select to_jsonb(g) - 'player_id' from public.player_progress g where g.player_id = v_player_id),
      'statistics', (select to_jsonb(t) - 'player_id' from public.player_statistics t where t.player_id = v_player_id),
      'codex', (select coalesce(jsonb_agg(to_jsonb(c) - 'player_id' - 'entry_id'), '[]') from public.codex_entries c
        where c.player_id = v_player_id)
    ),
    'state_changes', '{}'::jsonb,
    'error_code', null,
    'message', null
  );
end $$;

revoke all on function public.initialize_player(uuid) from public, anon;
grant execute on function public.initialize_player(uuid) to authenticated;
