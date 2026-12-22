-- SHP-02~07. 저장은 products, 응답은 slots. 배열 인덱스가 슬롯 번호와 일치해야 한다.
create function public._shop_store(p_user uuid, p_state jsonb) returns void
language plpgsql set search_path = '' as $$
begin
  if not (select count(*)=3 and count(distinct x->>'relic_id')=3
      and count(*) filter (where x @> '{"is_locked":true}')<=1
      and count(*) filter (where x->'slot_index'=to_jsonb(n-1)
        and jsonb_typeof(x->'is_locked')='boolean' and jsonb_typeof(x->'is_purchased')='boolean'
        and not x @> '{"is_locked":true,"is_purchased":true}'
        and x->>'relic_id' in (select r->>'relic_id' from public._relic_rules(p_user,'relics') r))=3
      from jsonb_array_elements(p_state->'products') with ordinality a(x,n))
    or (p_state->>'free_refresh_remaining')::int not between 0 and (p_state->>'free_refresh_granted_max')::int
    or (p_state->>'free_refresh_granted_max')::int not between 0 and 2
    or not (p_state ?& array['shop_version','has_new','free_refresh_remaining','free_refresh_granted_max',
      'purchase_count','refresh_count','spent_ether']) then
    raise exception 'INVALID_GAME_STATE';
  end if;
  update public.game_saves set shop_state=p_state where player_id=p_user;
  if not found then raise exception 'INVALID_GAME_STATE'; end if;
end $$;
revoke all on function public._shop_store(uuid, jsonb) from public, anon, authenticated;

create function public._shop_snapshot(p_user uuid) returns jsonb
language sql stable set search_path = '' as $$
  select (shop_state-'products') || jsonb_build_object('slots',shop_state->'products')
    from public.game_saves where player_id=p_user;
$$;
revoke all on function public._shop_snapshot(uuid) from public, anon, authenticated;

create function public._shop_rules(p_user uuid, p_content text) returns jsonb
language sql stable set search_path = '' as $$
  select b.rule_data from public.game_saves s join public.game_runs r using(player_id,run_id)
    join public.balance_rules b using(balance_version_id)
    where s.player_id=p_user and b.system_type='shop' and b.content_id=p_content
      and (p_content='shop_config' or least(s.highest_level,99) between
        (b.rule_data->>'min_level')::int and (b.rule_data->>'max_level')::int);
$$;
revoke all on function public._shop_rules(uuid, text) from public, anon, authenticated;

-- CDX-10/11에서 비율 단위의 성장 보너스와 무료 횟수를 연결한다.
create function public._shop_weights(p_rule jsonb, p_rare numeric, p_legendary numeric) returns jsonb
language sql immutable set search_path = '' as $$
  select jsonb_build_object('common',(p_rule->>'common_weight')::numeric-100*(p_rare+p_legendary),
    'rare',(p_rule->>'rare_weight')::numeric+100*p_rare,
    'legendary',(p_rule->>'legendary_weight')::numeric+100*p_legendary);
$$;
revoke all on function public._shop_weights(jsonb, numeric, numeric) from public, anon, authenticated;

-- 후보 수가 등급 확률에 영향을 주지 않게 등급별 가중치의 누적합에서 한 번 뽑는다.
create function public._shop_draw(p_pool jsonb, p_weights jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  roll double precision := random();
  chosen jsonb;
begin
  with grades as (
    select distinct r->>'grade' g, (p_weights->>(r->>'grade'))::numeric w from jsonb_array_elements(p_pool) r
  ), ranges as (
    select g, sum(w) over(order by g) upper_bound, sum(w) over() total from grades where w>0
  )
  select r into chosen from jsonb_array_elements(p_pool) r
    where r->>'grade'=(select g from ranges where upper_bound>roll*total order by g limit 1)
    order by random() limit 1;
  if chosen is null then raise exception using message='SHOP_GENERATION_FAILED',hint='INVALID_GAME_STATE'; end if;
  return chosen;
end $$;
revoke all on function public._shop_draw(jsonb, jsonb) from public, anon, authenticated;

create function public._shop_unlocked_ids(p_products jsonb) returns text[]
language sql immutable set search_path = '' as $$
  select array(select x->>'relic_id' from jsonb_array_elements(p_products) x
    where x @> '{"is_locked":false}' order by x->>'relic_id');
$$;
revoke all on function public._shop_unlocked_ids(jsonb) from public, anon, authenticated;

create function public._shop_generate(p_user uuid, p_refresh_type text, p_guarantee_common boolean) returns jsonb
language plpgsql set search_path = '' as $$
declare
  st jsonb;
  equipped jsonb;
  cfg jsonb;
  weights jsonb;
  catalog jsonb;
  candidates jsonb;
  pool jsonb;
  held jsonb;
  slots jsonb;
  item jsonb;
  idx int;
  legends int;
  guarantee boolean;
begin
  select shop_state,relic_state into st,equipped from public.game_saves where player_id=p_user for update;
  if not found or p_refresh_type is null or p_refresh_type not in ('initial','manual','auto') then
    raise exception 'INVALID_GAME_STATE';
  end if;
  cfg := public._shop_rules(p_user,'shop_config');
  weights := public._shop_weights(public._shop_rules(p_user,'shop_probability_table'),0,0);
  if cfg is null then raise exception 'INVALID_GAME_STATE'; end if;
  if p_refresh_type='initial' then
    st := '{"shop_version":0,"products":[],"free_refresh_remaining":0,"free_refresh_granted_max":0,
      "refresh_count":0,"purchase_count":0,"spent_ether":0}';
    guarantee := (cfg->>'guarantee_common_at_start')::boolean;
  else
    if st->>'shop_version' is null then raise exception 'INVALID_GAME_STATE'; end if;
    guarantee := p_refresh_type='auto' and p_guarantee_common and (cfg->>'guarantee_common_on_first_ether')::boolean;
    select x into held from jsonb_array_elements(st->'products') x where x @> '{"is_locked":true}';
  end if;

  select jsonb_agg(r) into catalog from public._relic_rules(p_user,'relics') r;
  select coalesce(jsonb_agg(r),'[]') into candidates from jsonb_array_elements(catalog) r
    where r->>'relic_id' is distinct from held->>'relic_id'
      and not equipped @> jsonb_build_array(jsonb_build_object('relic_id',r->>'relic_id'));
  for attempt in 0..(cfg->>'max_reroll_attempts')::int loop
    pool := candidates;
    slots := '[]';
    for i in 0..(cfg->>'slot_count')::int-1 loop
      if i=(held->>'slot_index')::int then
        slots := slots || (held || '{"is_new_slot":false}'::jsonb);
      else
        item := public._shop_draw(pool,weights);
        slots := slots || jsonb_build_object('slot_index',i,'relic_id',item->>'relic_id',
          'is_locked',false,'is_purchased',false,'is_new_slot',true);
        select coalesce(jsonb_agg(r),'[]') into pool from jsonb_array_elements(pool) r where r<>item;
      end if;
    end loop;
    if guarantee and not exists (select from jsonb_array_elements(catalog) r
        join jsonb_array_elements(slots) x on x->>'relic_id'=r->>'relic_id' where r->>'grade'='common')
        and pool @> '[{"grade":"common"}]' then
      item := public._shop_draw(pool,'{"common":1}');
      select (x->>'slot_index')::int into idx from jsonb_array_elements(slots) x
        where x @> '{"is_locked":false}' order by random() limit 1;
      slots := jsonb_set(slots,array[idx::text,'relic_id'],item->'relic_id');
    end if;
    exit when pool='[]' or public._shop_unlocked_ids(slots)<>public._shop_unlocked_ids(st->'products');
  end loop;

  select count(*) into legends from jsonb_array_elements(catalog) r
    join jsonb_array_elements(slots) x on x->>'relic_id'=r->>'relic_id'
    where r->>'grade'='legendary' and x @> '{"is_new_slot":true}';
  perform public._shop_store(p_user,st || jsonb_build_object('products',slots,'has_new',p_refresh_type='auto',
    'shop_version',(st->>'shop_version')::bigint+1));
  return jsonb_build_object('slots',slots,'new_legendary_count',legends,'is_triple_legendary',legends=3);
end $$;
revoke all on function public._shop_generate(uuid, text, boolean) from public, anon, authenticated;

create function public._shop_auto_refresh(p_user uuid, p_is_first_sale_ether boolean) returns jsonb
language sql set search_path = '' as $$
  select public._shop_generate(p_user,'auto',p_is_first_sale_ether);
$$;
revoke all on function public._shop_auto_refresh(uuid, boolean) from public, anon, authenticated;

-- API-01 확인 요청에서 표시 당시의 회차와 상품 버전을 전달한다.
create function public._shop_mark_seen(p_user uuid, p_run_id uuid, p_shop_version bigint) returns void
language sql set search_path = '' as $$
  update public.game_saves set shop_state=jsonb_set(shop_state,'{has_new}','false')
    where player_id=p_user and run_id=p_run_id and shop_state->'shop_version'=to_jsonb(p_shop_version)
      and shop_state @> '{"has_new":true}';
$$;
revoke all on function public._shop_mark_seen(uuid, uuid, bigint) from public, anon, authenticated;
