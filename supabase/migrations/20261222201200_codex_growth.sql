-- 보상은 매번 등록 기록에서 계산한다. 발견, 레벨 수와 현재 장착 상태는 합계에 넣지 않는다.
create function public._codex_growth(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  with items as (
    select d, c.content_id is not null owned
      from public._codex_rules(p_user,'codex_items') d
      left join public.codex_entries c on c.player_id=p_user and c.content_id=d->>'content_id'
        and c.category=d->>'category' and c.status='registered'
  ), totals as (
    select count(*) filter(where owned) n,
      coalesce(sum((d->>'start_gold')::int) filter(where owned),0) gold,
      coalesce(sum((d->>'rare_weight')::numeric) filter(where owned),0)/sum((d->>'rare_weight')::numeric) rare,
      coalesce(sum((d->>'legendary_weight')::numeric) filter(where owned),0)/sum((d->>'legendary_weight')::numeric) legendary,
      count(*) filter(where owned and d->>'category'='synergy') synergies,
      count(*) filter(where owned and d->>'category'='buff') buffs
    from items
  ), categories as (
    select d->>'category' category,count(*) filter(where owned) registered,min((d->>'sort_order')::int) pos
      from items group by 1
  ), progress as (
    select cfg, jsonb_object_agg(category,registered) counts,
      coalesce(jsonb_agg(category order by pos) filter(where registered=(cfg->>(category || '_target'))::int),'[]') done,
      sum((cfg->>(category || '_target'))::int) target
      from categories cross join public._codex_rules(p_user,'codex_config') cfg group by cfg
  )
  select jsonb_build_object('registered',n,'target',target,'counts',counts,'completed_categories',done,
    'is_complete',n=target,'gold_bonus',gold + case when done ? 'equipment' then (cfg->>'equipment_gold')::int else 0 end
      + case when n=target then (cfg->>'complete_gold')::int else 0 end,
    'ether_bonus',synergies*(cfg->>'synergy_ether')::int
      + case when done ? 'synergy' then (cfg->>'synergy_completion_ether')::int else 0 end,
    'free_refresh_max',case when done ? 'relic' then (cfg->>'relic_refresh')::int else 0 end
      + case when n=target then (cfg->>'complete_refresh')::int else 0 end,
    'rare_bonus',rare*(cfg->>'rare_cap')::numeric,'legendary_bonus',legendary*(cfg->>'legendary_cap')::numeric,
    'buff_bonus',buffs*(cfg->>'buff_bonus')::numeric
      + case when done ? 'buff' then (cfg->>'buff_completion_bonus')::numeric else 0 end)
  from totals cross join progress;
$$;
revoke all on function public._codex_growth(uuid) from public, anon, authenticated;

create function public._codex_snapshot(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  select jsonb_build_object('growth',public._codex_growth(p_user),'last_category',p.last_codex_category,
    'cover_seen',coalesce((p.presentation_state->>'codex_cover_seen')::boolean,false),
    'entries',coalesce((select jsonb_agg(jsonb_build_object('category',c.category,'content_id',c.content_id,
      'status',c.status,'is_new',c.is_new,'highest_level',c.highest_level,'acquired_levels',c.acquired_levels)
      order by c.content_id) from public.codex_entries c where c.player_id=p_user),'[]'))
    from public.player_progress p where p.player_id=p_user;
$$;
revoke all on function public._codex_snapshot(uuid) from public, anon, authenticated;

-- 반환된 growth는 다음 신규 지급분에 쓴다. 잔액과 진행 중인 버프는 여기서 바꾸지 않는다.
create function public._codex_finalize(p_user uuid, p_new_ids text[]) returns jsonb
language plpgsql set search_path = '' as $$
declare
  previous public.player_progress;
  snapshot jsonb;
  growth jsonb;
  completed jsonb;
  first_all boolean;
  events jsonb := '[]';
begin
  select * into previous from public.player_progress where player_id=p_user for update;
  if not found then raise exception 'INVALID_GAME_STATE'; end if;
  snapshot := public._codex_snapshot(p_user);
  growth := snapshot->'growth';
  if growth is null or growth='null'::jsonb then raise exception 'INVALID_GAME_STATE'; end if;
  select coalesce(jsonb_agg(id order by n),'[]') into completed
    from jsonb_array_elements_text(growth->'completed_categories') with ordinality a(id,n)
    where not previous.completed_categories ? id;
  first_all := (growth->>'is_complete')::boolean and not previous.is_codex_complete;
  if completed<>'[]' or first_all then
    perform public._shop_apply_codex_reward(p_user,(growth->>'free_refresh_max')::int);
    update public.player_progress set completed_categories=growth->'completed_categories',
      is_codex_complete=(growth->>'is_complete')::boolean,updated_at=now() where player_id=p_user;
  end if;
  if cardinality(p_new_ids)>0 or completed<>'[]' or first_all then
    events := jsonb_build_array(jsonb_build_object('registered_ids',coalesce(p_new_ids,'{}'),
      'completed_categories',completed,'is_complete',first_all));
  end if;
  return jsonb_build_object('codex',snapshot,'codex_events',events);
end $$;
revoke all on function public._codex_finalize(uuid, text[]) from public, anon, authenticated;
