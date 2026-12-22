-- 시너지 등록은 유지하고 화면에 표시한 ID만 읽음 처리한다.
create function public._synergy_mark_codex_seen(p_user uuid, p_ids text[]) returns void
language sql set search_path = '' as $$
  update public.codex_entries set is_new=false,updated_at=now()
    where player_id=p_user and category='synergy' and content_id=any(p_ids) and is_new;
$$;
revoke all on function public._synergy_mark_codex_seen(uuid, text[]) from public, anon, authenticated;
