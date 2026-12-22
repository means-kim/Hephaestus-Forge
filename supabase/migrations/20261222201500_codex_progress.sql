-- update_play_state가 세션·버전 검사 후 호출한다. 항목 전체나 클라이언트의 성장값은 받지 않는다.
create function public._codex_apply_progress(p_user uuid, p_seen text[], p_last text, p_cover boolean) returns void
language plpgsql set search_path = '' as $$
begin
  if p_last is not null and p_last not in ('equipment','relic','synergy','buff') then
    raise exception 'INVALID_REQUEST';
  end if;
  update public.codex_entries set is_new=false,updated_at=now()
    where player_id=p_user and category<>'synergy' and content_id=any(p_seen) and is_new;
  perform public._synergy_mark_codex_seen(p_user,p_seen);
  update public.player_progress set last_codex_category=coalesce(p_last,last_codex_category),
    presentation_state=case when p_cover then jsonb_set(presentation_state,'{codex_cover_seen}','true')
      else presentation_state end,updated_at=now()
    where player_id=p_user and ((p_last is not null and p_last is distinct from last_codex_category)
      or (p_cover and not presentation_state @> '{"codex_cover_seen":true}'));
end $$;
revoke all on function public._codex_apply_progress(uuid, text[], text, boolean) from public, anon, authenticated;

-- 새 회차에서만 호출한다. 초기 보상 중복 방지는 재화 함수가 맡는다.
create function public._codex_init_currency(p_user uuid) returns jsonb
language plpgsql set search_path = '' as $$
declare
  growth jsonb := public._codex_growth(p_user);
begin
  if growth is null then raise exception 'INVALID_GAME_STATE'; end if;
  return public._currency_init_run(p_user,(growth->>'gold_bonus')::bigint,(growth->>'ether_bonus')::int);
end $$;
revoke all on function public._codex_init_currency(uuid) from public, anon, authenticated;
