-- CORE-01: WebGL 빌드에서 로그인과 RPC 호출을 확인하는 테스트 함수
create or replace function public.ping_auth(p_request_id uuid)
returns jsonb
language sql
stable
security invoker
set search_path = ''
as $$
  select jsonb_build_object(
    'ok', true,
    'error', null,
    'state', '{}'::jsonb,
    'result', jsonb_build_object('request_id', p_request_id, 'user_id', auth.uid())
  );
$$;

revoke all on function public.ping_auth(uuid) from public, anon;
grant execute on function public.ping_auth(uuid) to authenticated;
