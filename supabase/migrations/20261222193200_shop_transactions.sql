-- SHP-08~12. 공통 요청 경로가 세션·저장 버전·재시도를 처리한다.
create function public._shop_check(p_user uuid, p_run uuid, p_payload jsonb, p_action text) returns jsonb
language plpgsql set search_path = '' as $$
declare
  st jsonb;
  product jsonb;
begin
  select shop_state into st from public.game_saves
    where player_id=p_user and run_id=p_run and ending_phase is null for update;
  if not found or st->>'shop_version' is null then raise exception 'INVALID_GAME_STATE'; end if;
  if p_payload->'shop_version' is distinct from st->'shop_version' then raise exception 'SHOP_CHANGED'; end if;
  if p_action='refresh' then return st; end if;
  if not coalesce(p_payload->'slot_index' in ('0'::jsonb,'1'::jsonb,'2'::jsonb),false) then
    raise exception using message='INVALID_SHOP_SLOT',hint='INVALID_REQUEST';
  end if;
  product := st->'products'->((p_payload->>'slot_index')::numeric::int);
  if product is null or product->'relic_id' is distinct from p_payload->'relic_id' then
    raise exception 'SHOP_CHANGED';
  end if;
  if product @> '{"is_purchased":true}' then
    raise exception using message=case when p_action='lock' then 'CANNOT_LOCK_PURCHASED' else 'ALREADY_PURCHASED' end,
      hint='SHOP_CHANGED';
  end if;
  return st;
end $$;
revoke all on function public._shop_check(uuid, uuid, jsonb, text) from public, anon, authenticated;

create function public._handle_refresh_shop(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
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
  return jsonb_build_object('result',(generated-'slots') || jsonb_build_object('refreshed_slots',generated->'slots'),
    'state_changes',jsonb_build_object('shop',public._shop_snapshot(p_player_id),
      'currency',public._currency_snapshot(p_player_id)));
end $$;
revoke all on function public._handle_refresh_shop(uuid, uuid, jsonb) from public, anon, authenticated;

create function public._handle_toggle_shop_lock(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  st jsonb := public._shop_check(p_player_id,p_run_id,p_payload,'lock');
  products jsonb;
begin
  select jsonb_agg(x || jsonb_build_object('is_locked',
    x->'slot_index'=p_payload->'slot_index' and not (x->>'is_locked')::boolean) order by x->'slot_index')
    into products from jsonb_array_elements(st->'products') x;
  perform public._shop_store(p_player_id,jsonb_set(st,'{products}',products));
  return jsonb_build_object('result','{}'::jsonb,'state_changes',jsonb_build_object('shop',public._shop_snapshot(p_player_id)));
end $$;
revoke all on function public._handle_toggle_shop_lock(uuid, uuid, jsonb) from public, anon, authenticated;

create function public._handle_purchase_relic(p_player_id uuid, p_run_id uuid, p_payload jsonb) returns jsonb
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
  return jsonb_build_object('result',jsonb_build_object('relic_id',incoming,'price',price,'refund',refund,
    'replaced_relic_id',removed->'relic_id','relic_slot',equipped->'slot_index','ether_delta',delta,
    'ether_overflow',excess,'synergy',change_set),'state_changes',jsonb_build_object(
    'shop',public._shop_snapshot(p_player_id),'currency',public._currency_snapshot(p_player_id),
    'relics',public._relic_snapshot(p_player_id),'buffs',public._buff_snapshot(p_player_id),
    'synergy_records',records,'synergy',public._synergy_active(p_player_id),
    'enhance',jsonb_build_object('preview',public._enhance_preview(p_player_id))));
end $$;
revoke all on function public._handle_purchase_relic(uuid, uuid, jsonb) from public, anon, authenticated;

create function public.refresh_shop(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb)
returns jsonb language sql security definer set search_path = '' as $$
  select public._run_request('refresh_shop',true,p_request_id,p_run_id,p_session_id,p_expected_version,p_payload);
$$;
revoke all on function public.refresh_shop(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.refresh_shop(uuid, uuid, uuid, bigint, jsonb) to authenticated;

create function public.toggle_shop_lock(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb)
returns jsonb language sql security definer set search_path = '' as $$
  select public._run_request('toggle_shop_lock',true,p_request_id,p_run_id,p_session_id,p_expected_version,p_payload);
$$;
revoke all on function public.toggle_shop_lock(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.toggle_shop_lock(uuid, uuid, uuid, bigint, jsonb) to authenticated;

create function public.purchase_relic(p_request_id uuid, p_run_id uuid, p_session_id uuid, p_expected_version bigint, p_payload jsonb)
returns jsonb language sql security definer set search_path = '' as $$
  select public._run_request('purchase_relic',true,p_request_id,p_run_id,p_session_id,p_expected_version,p_payload);
$$;
revoke all on function public.purchase_relic(uuid, uuid, uuid, bigint, jsonb) from public, anon, authenticated;
grant execute on function public.purchase_relic(uuid, uuid, uuid, bigint, jsonb) to authenticated;
