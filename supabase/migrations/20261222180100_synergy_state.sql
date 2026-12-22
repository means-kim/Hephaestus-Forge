-- 장착 목록과 회차 버전에서 매번 계산한다. 보관 중인 SB04는 저장하되 판정에 넣지 않는다.
create function public._synergy_active(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  with state as (
    select s.*, r.balance_version_id from public.game_saves s join public.game_runs r using(player_id,run_id)
      where s.player_id=p_user
  ), rules as (
    select b.* from public.balance_rules b join state using(balance_version_id) where b.system_type='synergy'
  ), active as (
    select rule_data->>'synergy_id' as id from rules, state s
    where content_id='synergies' and jsonb_array_length(rule_data->'required_relic_ids')=3
      and (select jsonb_agg(x->'relic_id') from jsonb_array_elements(s.relic_state) x)
        @> (rule_data->'required_relic_ids')
  )
  select jsonb_build_object(
    'active_ids',coalesce((select jsonb_agg(id order by id) from active),'[]'),
    'modifiers',coalesce((select jsonb_agg(rule_data order by rule_level) from rules
      where content_id='synergy_effects' and rule_data->>'synergy_id' in (select id from active)),'[]'),
    'pending',coalesce((select jsonb_agg(p order by (p->>'acquired_order')::bigint)
      from jsonb_array_elements(s.pending_effects) p where p->>'remaining_uses'='1'
        and ((p->>'effect_id' in ('SB01','SB02','SB03') and p->>'owner_type'='player')
          or (p->>'effect_id'='SB04' and p->>'owner_type'='equipment'
            and (p->>'equipment_instance_id')::uuid=(s.equipment_state->>'instance_id')::uuid))),'[]'))
  from state s;
$$;
revoke all on function public._synergy_active(uuid) from public, anon, authenticated;

-- 구매 거래에서만 호출한다. 같은 구매로 두 조합이 동시에 완성될 수 있다.
create function public._synergy_record(p_user uuid, p_acquired_relic_id text, p_active_before text[]) returns jsonb
language plpgsql set search_path = '' as $$
declare
  run_key uuid;
  version_key text;
  history jsonb;
  current_ids jsonb;
  discovered jsonb := '[]';
  activated jsonb := '[]';
  lost jsonb;
  sid text;
  tier text;
begin
  select s.run_id,r.balance_version_id,coalesce(r.run_statistics->'synergy_activations','[]')
    into run_key,version_key,history
    from public.game_saves s join public.game_runs r using(player_id,run_id)
    where s.player_id=p_user and r.status='in_progress' for update of s,r;
  if not found then raise exception using errcode='P0001', message='INVALID_GAME_STATE'; end if;
  if not exists (select from public.game_saves s, jsonb_array_elements(s.relic_state) x
      where s.player_id=p_user and x->>'relic_id'=p_acquired_relic_id) then
    raise exception using errcode='P0001', message='INVALID_RELIC';
  end if;
  current_ids := public._synergy_active(p_user)->'active_ids';
  for sid in select rule_data->>'synergy_id' from public.balance_rules
      where balance_version_id=version_key and system_type='synergy' and content_id='synergies'
        and (rule_data->'required_relic_ids') ? p_acquired_relic_id order by rule_level
  loop
    insert into public.codex_entries(player_id,category,content_id,status)
      values(p_user,'synergy',sid,'discovered') on conflict(player_id,content_id) do nothing;
    if found then discovered := discovered || jsonb_build_array(sid); end if;
    if not (current_ids ? sid) or sid=any(coalesce(p_active_before,'{}')) then continue; end if;

    update public.codex_entries set status='registered',is_new=true,updated_at=now()
      where player_id=p_user and content_id=sid and status='discovered';
    if found then
      tier := 'first_completion';
    elsif history ? sid then
      tier := 'reactivated_this_run';
    else
      tier := 'completed_before';
    end if;
    if not (history ? sid) then history := history || jsonb_build_array(sid); end if;
    activated := activated || jsonb_build_object('synergy_id',sid,'tier',tier);
  end loop;
  if activated <> '[]' then
    update public.game_runs set run_statistics=jsonb_set(run_statistics,'{synergy_activations}',history)
      where run_id=run_key;
  end if;
  select coalesce(jsonb_agg(id order by id),'[]') into lost
    from unnest(p_active_before) id where not (current_ids ? id);
  return jsonb_build_object('discovered',discovered,'activated',activated,'deactivated',lost,
    'is_dual',jsonb_array_length(current_ids)>=2 and activated <> '[]');
end $$;
revoke all on function public._synergy_record(uuid, text, text[]) from public, anon, authenticated;

-- 새 회차에만 호출한다. 동일 회차의 복원·배치 변경에서는 호출하지 않는다.
create function public._synergy_init_run(p_user uuid) returns void
language sql set search_path = '' as $$
  update public.game_saves set pending_effects='[]' where player_id=p_user;
$$;
revoke all on function public._synergy_init_run(uuid) from public, anon, authenticated;

-- 게임 오버 처리에서 호출한다. 영구 기록과 회차 활성화 이력은 남긴다.
create function public._synergy_end_run(p_user uuid) returns void
language sql set search_path = '' as $$
  update public.game_saves set pending_effects='[]' where player_id=p_user and pending_effects<>'[]';
$$;
revoke all on function public._synergy_end_run(uuid) from public, anon, authenticated;

-- 장비 판매·파괴 시 해당 장비의 보장만 만료한다. 보관이나 교환은 대상이 아니다.
create function public._synergy_remove_equipment(p_user uuid, p_equipment_id uuid) returns void
language sql set search_path = '' as $$
  update public.game_saves s set pending_effects=(
    select coalesce(jsonb_agg(p order by n),'[]') from jsonb_array_elements(s.pending_effects) with ordinality a(p,n)
    where p->>'effect_id' <> 'SB04' or (p->>'equipment_instance_id')::uuid is distinct from p_equipment_id)
  where s.player_id=p_user and p_equipment_id is not null;
$$;
revoke all on function public._synergy_remove_equipment(uuid, uuid) from public, anon, authenticated;
