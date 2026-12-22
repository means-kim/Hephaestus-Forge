-- CDX-11. 최초 생성 전에는 _shop_generate가 최대치로 초기화한다.
create function public._shop_apply_codex_reward(p_user uuid, p_max int) returns void
language plpgsql set search_path = '' as $$
declare
  st jsonb;
  granted int;
begin
  select shop_state into st from public.game_saves where player_id=p_user for update;
  if not found or st->>'shop_version' is null then return; end if;
  granted := (st->>'free_refresh_granted_max')::int;
  if p_max>granted then
    perform public._shop_store(p_user,st || jsonb_build_object('free_refresh_granted_max',p_max,
      'free_refresh_remaining',(st->>'free_refresh_remaining')::int+p_max-granted));
  end if;
end $$;
revoke all on function public._shop_apply_codex_reward(uuid, int) from public, anon, authenticated;
