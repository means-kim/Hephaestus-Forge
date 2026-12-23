-- ANA-09·10. 원인은 강화·시작·판매·구매·갱신의 이벤트 UUID다.
create function public._log_money(c public.game_events, source_id uuid, unit text, reason text,
    before_amount bigint, after_amount bigint, lost bigint default 0, item text default null)
returns void language plpgsql set search_path = '' as $$
begin
  if before_amount=after_amount and lost=0 then return; end if;
  insert into public.currency_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,
    elapsed_ms,active_ms,is_test,source_event_id,currency_type,change_type,amount_before,delta_amount,amount_after,
    lost_amount,source_system,source_content_id)
  values(gen_random_uuid(),c.analytics_player_id,c.run_id,nextval('public.analytics_server_sequence'),'server',c.occurred_at,
    c.elapsed_ms,c.active_ms,c.is_test,source_id,unit,reason,before_amount,after_amount-before_amount,after_amount,
    lost,c.event_type,item);
end $$;

create index enhancement_equipment_cost on public.enhancement_logs(run_id,equipment_instance_id);

create function public._log_sale(c public.game_events, b public.game_saves, a public.game_saves, sale jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  x jsonb; eq jsonb; id uuid; src uuid:=gen_random_uuid(); route text:=sale->>'sale_type';
  bulk boolean:=route='bulk'; lv int; prior bigint:=a.current_gold-(sale->>'total_gold')::bigint;
begin
  if bulk then
    perform public._log_event(c,'sell','equipment_batch_sell',jsonb_build_object(
      'count',jsonb_array_length(sale->'sold'),'gold',sale->'total_gold','ether',sale->'total_ether'),null,src);
  end if;
  for x in select * from jsonb_array_elements(sale->'sold') loop
    id:=(x->>'equipment_id')::uuid;
    eq:=public._equipment_find(b,id);
    lv:=(x->>'level')::int;
    insert into public.sale_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,elapsed_ms,
      active_ms,is_test,equipment_instance_id,equipment_id,sale_level,equipment_grade,initial_level,equipment_lifetime_ms,
      equipment_attempts,equipment_total_cost,base_price,final_price,bonus_data,ether_earned,gold_before,gold_after,
      sale_source,batch_id,is_auto,is_batch,has_reward)
    select case when bulk then gen_random_uuid() else src end,c.analytics_player_id,c.run_id,
      nextval('public.analytics_server_sequence'),'server',c.occurred_at,c.elapsed_ms,c.active_ms,c.is_test,id,
      case when route='auto' then 'EQ-'||lpad((lv/5+1)::text,3,'0') else eq->>'equipment_id' end,
      lv,public._log_grade(c.run_id,lv),(eq->>'initial_level')::int,
      floor(extract(epoch from c.occurred_at-(eq->>'created_at')::timestamptz)*1000),
      count(*),coalesce(sum(h.actual_cost),0),(x->>'base_price')::bigint,(x->>'gold')::bigint,
      jsonb_build_object('bonus_multiplier',x->'bonus_multiplier','extra_triggered',x->'extra_triggered',
        'consumed_relic_ids',x->'consumed_relic_ids'),(x->>'ether')::int,prior,a.current_gold,
      route,case when bulk then src end,route='auto',bulk,x->>'kind'='normal'
    from public.enhancement_logs h where h.run_id=c.run_id and h.equipment_instance_id=id;
  end loop;
  perform public._log_money(c,src,'gold','sale',prior,a.current_gold,(sale->>'gold_overflow')::bigint);
  perform public._log_money(c,src,'ether','sale',b.current_ether,a.current_ether,(sale->>'ether_overflow')::bigint);
end $$;

create or replace function public._log_economy(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  k text:=c.event_type; auto_action jsonb:=res->'auto_action'; flow jsonb:=changes->'flow';
  sale jsonb:=case when res ? 'sold' then res else coalesce(res#>'{auto_action,sale}',res->'sale') end;
  info jsonb; paid bigint; target int; store jsonb; shortage text;
begin
  if k='start_game' then
    perform public._log_money(c,c.event_id,'gold','initial',0,a.current_gold);
    perform public._log_money(c,c.event_id,'ether','initial',0,a.current_ether);
  elsif k in ('enhance_equipment','enhance_final') then
    paid:=b.current_gold-(res->>'actual_cost')::bigint;
    perform public._log_money(c,c.event_id,'gold','enhance',b.current_gold,paid);
    perform public._log_money(c,c.event_id,'gold','great_success_refund',paid,paid+(res->>'refund_gold')::bigint);
    if changes#>>'{enhance,target_enabled}'='true' then
      target:=(changes#>>'{enhance,target_level}')::int;
      if target between b.current_level+1 and (res->>'level_after')::int then
        info:=jsonb_build_object('target_level',target,'equipment_id',res->'equipment_id','level',res->'level_after');
        perform public._log_event(c,'equipment','target_reached',info);
        if res->>'level_after'='99' then
          perform public._log_event(c,'equipment','target_99_protected',info);
        end if;
      end if;
    end if;
    if auto_action->>'type'='stored' then store:=auto_action; end if;
    select event_type into shortage from public.game_events where run_id=c.run_id and event_source='server'
      and event_type in ('recovery_available','recovery_success') order by event_sequence desc limit 1;
    if shortage='recovery_available' then perform public._log_event(c,'currency','recovery_success'); end if;
  elsif k='update_target_level' then
    perform public._log_event(c,'equipment','target_set',jsonb_build_object(
      'target_level',changes#>'{enhance,target_level}','enabled',changes#>'{enhance,target_enabled}'));
  elsif k='store_equipment' then store:=res;
  elsif k='swap_equipment' then
    perform public._log_event(c,'storage','equipment_swap',jsonb_build_object('slot_index',res->'slot_index',
      'previous_id',b.equipment_state->'instance_id','equipment_id',a.equipment_state->'instance_id'));
  elsif k='purchase_relic' then
    --  교체 구매는 서버가 환급과 가격의 차액만 정산한다.
    perform public._log_event(c,'relic','relic_purchase',jsonb_build_object(
      'price',res->'price','refund',res->'refund','slot_index',res->'relic_slot','order',a.shop_state->'purchase_count',
      'level',b.current_level,'highest_level',b.highest_level,
      'grade',(select x->'grade' from jsonb_array_elements(b.shop_state->'products') x where x->'relic_id'=res->'relic_id')),
      res->>'relic_id',c.event_id);
    perform public._log_money(c,c.event_id,'ether',case when (res->>'ether_delta')::int>0 then 'relic_refund' else 'relic_purchase' end,
      b.current_ether,a.current_ether,(res->>'ether_overflow')::int,res->>'relic_id');
  elsif k='refresh_shop' then
    perform public._log_event(c,'shop',case when b.current_ether=a.current_ether then 'shop_free_refresh' else 'shop_refresh' end,
      jsonb_build_object('ether_before',b.current_ether,'ether_after',a.current_ether),null,c.event_id);
    perform public._log_money(c,c.event_id,'ether','shop_refresh',b.current_ether,a.current_ether);
  end if;

  if sale ? 'sold' then perform public._log_sale(c,b,a,sale); end if;
  if store is not null then
    info:=jsonb_build_object('equipment_id',store->'stored_equipment_id','slot_index',store->'slot_index');
    perform public._log_event(c,'storage',case when k='store_equipment' then 'equipment_store' else 'target_auto_store' end,info);
    if jsonb_array_length(b.inventory_state)<5 and jsonb_array_length(a.inventory_state)=5 then
      perform public._log_event(c,'storage','inventory_full',info);
    end if;
  end if;
  if flow->>'status' in ('recoverable','exhausted') and (flow->>'shortage')::bigint>0 then
    info:=jsonb_build_object('shortage',flow->'shortage','gold',flow->'gold','cost',flow->'cost');
    perform public._log_event(c,'currency','gold_insufficient',info);
    if flow->>'status'='recoverable' then
      perform public._log_event(c,'currency','recovery_available',jsonb_build_object('is_chance',flow->'is_chance'));
    end if;
  end if;
end $$;
revoke all on function public._log_money(public.game_events, uuid, text, text, bigint, bigint, bigint, text) from public, anon, authenticated;
revoke all on function public._log_sale(public.game_events, public.game_saves, public.game_saves, jsonb) from public, anon, authenticated;
revoke all on function public._log_economy(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
