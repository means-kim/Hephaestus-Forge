-- CDX-05/06/10. 상점 담당 호출부. 기존 거래 순서를 보존하고 최종 저장 뒤에만 기록한다.
create or replace function public._shop_generate(p_user uuid, p_refresh_type text, p_guarantee_common boolean) returns jsonb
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
  growth jsonb;
  free_max int;
begin
  select shop_state,relic_state into st,equipped from public.game_saves where player_id=p_user for update;
  if not found or p_refresh_type is null or p_refresh_type not in ('initial','manual','auto') then
    raise exception 'INVALID_GAME_STATE';
  end if;
  cfg := public._shop_rules(p_user,'shop_config');
  growth := public._codex_growth(p_user);
  weights := public._shop_weights(public._shop_rules(p_user,'shop_probability_table'),
    (growth->>'rare_bonus')::numeric,(growth->>'legendary_bonus')::numeric);
  if cfg is null then raise exception 'INVALID_GAME_STATE'; end if;
  if p_refresh_type='initial' then
    st := '{"shop_version":0,"products":[],"free_refresh_remaining":0,"free_refresh_granted_max":0,
      "refresh_count":0,"purchase_count":0,"spent_ether":0}';
    free_max := (growth->>'free_refresh_max')::int;
    st := st || jsonb_build_object('free_refresh_remaining',free_max,'free_refresh_granted_max',free_max);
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
  perform public._codex_discover_relics(p_user);
  return jsonb_build_object('slots',slots,'new_legendary_count',legends,'is_triple_legendary',legends=3);
end $$;
revoke all on function public._shop_generate(uuid, text, boolean) from public, anon, authenticated;

create or replace function public._handle_refresh_shop(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  st jsonb := public._shop_check(p_player_id,p_run_id,p_payload,'refresh');
  remaining int := (st->>'free_refresh_remaining')::int;
  cost int := 0;
  generated jsonb;
begin
  if remaining>0 then
    remaining := remaining-1;
  else
    cost := (public._shop_rules(p_player_id,'shop_config')->>'refresh_cost')::int;
    if (select current_ether from public.game_saves where player_id=p_player_id)<cost then
      raise exception 'INSUFFICIENT_ETHER';
    end if;
  end if;
  generated := public._shop_generate(p_player_id,'manual',false);
  if cost>0 then perform public._currency_spend(p_player_id,'ether',cost,'shop_refresh'); end if;
  select shop_state into st from public.game_saves where player_id=p_player_id;
  perform public._shop_store(p_player_id,st || jsonb_build_object('free_refresh_remaining',remaining,
    'refresh_count',(st->>'refresh_count')::bigint+1,'spent_ether',(st->>'spent_ether')::bigint+cost));
  return jsonb_build_object('result',(generated-'slots') || jsonb_build_object('refreshed_slots',generated->'slots','codex_events','[]'::jsonb),
    'state_changes',jsonb_build_object('codex',public._codex_snapshot(p_player_id),
      'shop',public._shop_snapshot(p_player_id),
      'currency',public._currency_snapshot(p_player_id)));
end $$;
revoke all on function public._handle_refresh_shop(uuid, uuid, jsonb) from public, anon, authenticated;

create or replace function public._handle_purchase_relic(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  st jsonb := public._shop_check(p_player_id,p_run_id,p_payload,'purchase');
  idx int := (p_payload->>'slot_index')::numeric::int;
  incoming text := p_payload->>'relic_id';
  target int;
  items jsonb;
  full_slots boolean;
  price int;
  balance int;
  refund int := 0;
  delta int;
  excess int := 0;
  before_ids text[];
  removed jsonb;
  equipped jsonb;
  change_set jsonb;
  records jsonb;
  book jsonb;
begin
  select relic_state,current_ether into items,balance from public.game_saves where player_id=p_player_id;
  if items @> jsonb_build_array(jsonb_build_object('relic_id',incoming)) then
    raise exception using message='RELIC_ALREADY_OWNED',hint='INVALID_RELIC';
  end if;
  select (r->>'price')::int into price from public._relic_rules(p_player_id,'relics') r where r->>'relic_id'=incoming;
  if price is null or price<=0 then raise exception 'INVALID_RELIC'; end if;
  select jsonb_array_length(items)>=(c->>'slot_count')::int into full_slots from public._relic_rules(p_player_id,'relic_config') c;
  if p_payload->>'replace_relic_slot' is null then
    if full_slots then raise exception using message='RELIC_SLOT_FULL',hint='INVALID_RELIC'; end if;
  else
    if not full_slots and balance>=price then raise exception using message='REPLACE_NOT_ALLOWED',hint='INVALID_REQUEST'; end if;
    select (x->>'slot_index')::int into target from jsonb_array_elements(items) x
      where x->'slot_index'=p_payload->'replace_relic_slot';
    if not found then raise exception using message='INVALID_REPLACE_SLOT',hint='INVALID_RELIC'; end if;
    refund := public._relic_refund_amount(p_player_id,target);
  end if;
  delta := refund-price;
  if balance+delta<0 then raise exception 'INSUFFICIENT_ETHER'; end if;
  before_ids := array(select jsonb_array_elements_text(public._synergy_active(p_player_id)->'active_ids'));
  if delta<0 then
    perform public._currency_spend(p_player_id,'ether',-delta,'relic_purchase');
  elsif delta>0 then
    excess := (public._currency_earn(p_player_id,'ether',delta,'relic_refund')->>'overflow')::int;
  end if;
  if target is not null then removed := public._relic_remove(p_player_id,target,'replace'); end if;
  equipped := public._relic_equip(p_player_id,incoming,target,price);
  change_set := public._synergy_record(p_player_id,incoming,before_ids);
  select coalesce(jsonb_agg(jsonb_build_object('category',category,'content_id',content_id,
    'status',status,'is_new',is_new) order by content_id),'[]') into records
    from public.codex_entries where player_id=p_player_id and category='synergy';
  st := jsonb_set(st,array['products',idx::text],
    (st->'products'->idx) || '{"is_purchased":true,"is_locked":false}'::jsonb);
  perform public._shop_store(p_player_id,st || jsonb_build_object('purchase_count',(st->>'purchase_count')::bigint+1,
    'spent_ether',(st->>'spent_ether')::bigint+greatest(0,-delta)));
  book := public._codex_finalize(p_player_id,public._codex_register_purchase(p_player_id,incoming,change_set));
  return jsonb_build_object('result',jsonb_build_object('relic_id',incoming,'price',price,'refund',refund,
    'replaced_relic_id',removed->'relic_id','relic_slot',equipped->'slot_index','ether_delta',delta,
    'ether_overflow',excess,'synergy',change_set,'codex_events',book->'codex_events'),'state_changes',jsonb_build_object(
    'codex',book->'codex','shop',public._shop_snapshot(p_player_id),'currency',public._currency_snapshot(p_player_id),
    'relics',public._relic_snapshot(p_player_id),'buffs',public._buff_snapshot(p_player_id),
    'synergy_records',records,'synergy',public._synergy_active(p_player_id),
    'enhance',jsonb_build_object('preview',public._enhance_preview(p_player_id))));
end $$;
revoke all on function public._handle_purchase_relic(uuid, uuid, jsonb) from public, anon, authenticated;
