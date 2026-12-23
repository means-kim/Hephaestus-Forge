-- ANA-11·13. 직전 도감은 응답의 등록·발견·레벨 차이를 계산할 때만 사용한다.
create or replace function public._log_book(kind text, u uuid)
returns jsonb language plpgsql set search_path = '' as $$
declare book jsonb;
begin
  if kind not in ('start_game','purchase_relic','refresh_shop','sell_equipment','sell_equipment_batch',
    'store_equipment','enhance_equipment','enhance_final') then return '{}'; end if;
  select coalesce(jsonb_object_agg(content_id,jsonb_build_array(status,acquired_levels)),'{}') into book
    from public.codex_entries where player_id=u;
  return jsonb_build_object('book',book,'done',coalesce((select completed_categories from public.player_progress where player_id=u),'[]'));
end $$;

create function public._log_codex(c public.game_events, snapshot jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  prior jsonb:=c.event_data->'book'; growth jsonb:=snapshot->'growth'; x jsonb; id text; lv jsonb;
  changed boolean:=false; category text; info jsonb;
begin
  if prior is null or snapshot is null then return; end if;
  for x in select * from jsonb_array_elements(snapshot->'entries') loop
    id:=x->>'content_id';
    category:=x->>'category';
    if prior->id->>0 is distinct from x->>'status' then
      info:=jsonb_build_object('category',category,'count',growth->'counts'->category,'registered',growth->'registered');
      if x->>'status'='registered' then
        perform public._log_event(c,'codex','codex_registered',info,id);
        changed:=true;
      else
        perform public._log_event(c,'codex','codex_discovered',info,id);
      end if;
    end if;
    if category='buff' then
      for lv in select * from jsonb_array_elements(x->'acquired_levels') loop
        if not coalesce(prior->id->1,'[]') @> jsonb_build_array(lv) then
          perform public._log_event(c,'codex','buff_level_recorded',jsonb_build_object('level',lv),id);
        end if;
      end loop;
    end if;
  end loop;
  if changed then
    for category in select * from jsonb_array_elements_text(growth->'completed_categories') loop
      if not (c.event_data->'done') ? category then
        perform public._log_event(c,'codex','codex_category_completed','{}',category);
      end if;
    end loop;
    if growth->>'is_complete'='true' then perform public._log_event(c,'codex','codex_completed'); end if;
    -- EQ-001은 시작 지급 장비로 성장량이 없다.
    if growth->>'registered'<>'1' then
      perform public._log_event(c,'codex','permanent_bonus_updated',jsonb_build_object('gold',growth->'gold_bonus',
        'ether',growth->'ether_bonus','rare',growth->'rare_bonus','legendary',growth->'legendary_bonus',
        'buff',growth->'buff_bonus','free_refresh',growth->'free_refresh_max'));
    end if;
  end if;
end $$;

create function public._log_shop(c public.game_events, b public.game_saves, a public.game_saves)
returns void language plpgsql set search_path = '' as $$
declare
  k text:=c.event_type; x jsonb; prev jsonb; product jsonb; weights jsonb; growth jsonb; since_ms bigint;
begin
  if k='start_game' or a.shop_state->'shop_version' is distinct from b.shop_state->'shop_version' then
    growth:=public._codex_growth(a.player_id);
    weights:=public._shop_weights(public._shop_rules(a.player_id,'shop_probability_table'),
      (growth->>'rare_bonus')::numeric,(growth->>'legendary_bonus')::numeric);
    select jsonb_agg(jsonb_build_object('slot',z->'slot_index','locked',z->'is_locked','new',z->'is_new_slot',
      'relic_id',z->'relic_id','grade',rule->'grade','price',rule->'price') order by z->'slot_index') into product
      from jsonb_array_elements(a.shop_state->'products') z join public._relic_rules(a.player_id,'relics') rule
        on rule->'relic_id'=z->'relic_id';
    perform public._log_event(c,'shop','shop_generated',jsonb_build_object('products',product,'weights',weights,
      'reason',case k when 'start_game' then 'initial' when 'refresh_shop' then 'manual' else 'auto' end,
      'free_remaining',a.shop_state->'free_refresh_remaining'));
  elsif k in ('toggle_shop_lock','purchase_relic') then
    for x in select * from jsonb_array_elements(a.shop_state->'products') loop
      prev:=b.shop_state->'products'->((x->>'slot_index')::int);
      if prev->'is_locked' is distinct from x->'is_locked' then
        since_ms:=null;
        if x->>'is_locked'='false' then
          select e.elapsed_ms into since_ms from public.game_events e where e.run_id=c.run_id
            and e.event_source='server' and e.event_type='shop_lock' and e.content_id=x->>'relic_id'
            and e.event_data->'slot'=x->'slot_index' order by event_sequence desc limit 1;
        end if;
        perform public._log_event(c,'shop',case when x->>'is_locked'='true' then 'shop_lock' else 'shop_unlock' end,
          jsonb_build_object('slot',x->'slot_index','duration_ms',c.elapsed_ms-since_ms),x->>'relic_id');
      end if;
    end loop;
  end if;
end $$;

create function public._log_relic(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  x jsonb; y jsonb; tag text; info jsonb; k text:=c.event_type; sid text;
  before_ids jsonb:=jsonb_path_query_array(b.relic_state,'$[*].relic_id');
  after_ids jsonb:=jsonb_path_query_array(a.relic_state,'$[*].relic_id');
  plan jsonb:=c.event_data->'plan'; fired jsonb:='[]'; sale jsonb; active jsonb;
  snap jsonb; mods jsonb; alt jsonb; base jsonb; cfg jsonb; diff jsonb; n int;
begin
  if k='start_game' or b.run_id<>a.run_id then return; end if;
  if k='purchase_relic' and res->>'replaced_relic_id' is not null then
    select value into x from jsonb_array_elements(b.relic_state) where value->'relic_id'=res->'replaced_relic_id';
    perform public._log_event(c,'relic','relic_remove',jsonb_build_object('slot',x->'slot_index','refund',res->'refund',
      'held_ms',floor(extract(epoch from c.occurred_at-(x->>'acquired_at')::timestamptz)*1000)),res->>'replaced_relic_id');
  end if;
  for x in select * from jsonb_array_elements(b.relic_state) loop
    tag:=x->>'relic_id';
    select value into y from jsonb_array_elements(a.relic_state) where value->'instance_id'=x->'instance_id';
    if k='move_relic' and x->'slot_index'<>y->'slot_index' then
      perform public._log_event(c,'relic','relic_move',jsonb_build_object('from',x->'slot_index','to',y->'slot_index'),tag);
    end if;
    if y is not null and (x->'current_charges'<>y->'current_charges' or x->'free_stock'<>y->'free_stock') then
      perform public._log_event(c,'relic','relic_charge_changed',jsonb_build_object('before',x->'current_charges',
        'after',y->'current_charges','stock_before',x->'free_stock','stock_after',y->'free_stock'),tag);
    end if;
  end loop;
  -- 같은 방어에서 protect와 consume이 함께 와도 유물별 한 건이다.
  for tag in select distinct e->>'relic_id' from jsonb_array_elements(res#>'{relic_changes,events}') e loop
    select jsonb_agg(e->'type') into info from jsonb_array_elements(res#>'{relic_changes,events}') e where e->>'relic_id'=tag;
    perform public._log_event(c,'relic','relic_trigger',jsonb_build_object('effects',info,
      'saved_gold',case when res->>'free_source'=tag then plan->'cost' end),tag);
    fired:=fired||jsonb_build_array(tag);
  end loop;
  for x in select * from jsonb_array_elements(plan#>'{relic,applied}') loop
    tag:=x->>'relic_id';
    if (x->>'multiplier')::numeric>1 then
      perform public._log_event(c,'relic','relic_amplified',jsonb_build_object('multiplier',x->'multiplier'),tag);
    end if;
    if tag='R02' and (res->>'actual_cost')::int>0 then
      n:=public._enhance_cost((public._enhance_rule(a.player_id,'enhance_costs',b.current_level)->>'cost')::bigint,
        (plan->'relic')-'cost_reductions')-(res->>'actual_cost')::int;
      if n>0 then perform public._log_event(c,'relic','relic_trigger',jsonb_build_object('saved_gold',n),tag); end if;
    end if;
    if tag in ('R10','R17','R20') and res->>'initial_result'='great_success' then
      -- +99 상한에서 여럿이 겹치면 이 유물이 없을 때보다 실제로 더 오른 단계만 남긴다.
      select round((e->>'value')::numeric*(x->>'multiplier')::numeric) into n
        from public._relic_rules(a.player_id,'relic_effects') e where e->>'relic_id'=tag
          and e->>'effect_type' in ('combo_additional_level','additional_level')
          and coalesce((e->>'threshold')::int,0)<=b.current_combo;
      n:=(res->>'applied_delta')::int-(res->>'rolled_delta')::int-(plan#>>'{relic,additional_level}')::int
        +n-coalesce((plan#>>'{buffs,B06,value}')::int,0);
      if n>0 then perform public._log_event(c,'relic','relic_trigger',jsonb_build_object('extra_levels',n),tag); end if;
    end if;
  end loop;
  sale:=case when res ? 'sold' then res else coalesce(res#>'{auto_action,sale}',res->'sale') end;
  for x in select * from jsonb_array_elements(sale->'sold') loop
    if x->>'extra_triggered'='true' then
      perform public._log_event(c,'relic','relic_trigger',jsonb_build_object('equipment_id',x->'equipment_id',
        'extra_gold',(x->>'gold')::bigint-round((x->>'base_price')::numeric*(x->>'bonus_multiplier')::numeric)),'R09');
    end if;
  end loop;
  for sid in select * from jsonb_array_elements_text(res#>'{synergy,discovered}') loop
    perform public._log_event(c,'synergy','synergy_discovered','{}',sid);
  end loop;
  if before_ids is distinct from after_ids then
    active:=public._synergy_active(a.player_id)->'active_ids';
    for x in select rule_data from public.balance_rules q join public.game_runs r using(balance_version_id)
      where r.run_id=c.run_id and q.content_id='synergies' loop
      sid:=x->>'synergy_id';
      if (before_ids @> (x->'required_relic_ids'))<>(after_ids @> (x->'required_relic_ids')) then
        perform public._log_event(c,'synergy',case when after_ids @> (x->'required_relic_ids') then 'synergy_activated'
          else 'synergy_deactivated' end,jsonb_build_object('required',x->'required_relic_ids','active',active,'level',a.current_level),sid);
      end if;
    end loop;
  end if;
  for x in select * from jsonb_array_elements(res#>'{synergy_changes,granted}') loop
    perform public._log_event(c,'synergy','synergy_triggered',jsonb_build_object('granted',x->'effect_id',
      'inherited_level',res->'inherited_level'),x->>'source_synergy_id');
  end loop;
  for x in select * from jsonb_array_elements(b.pending_effects) loop
    if (res#>'{synergy_changes,consumed}') ? (x->>'effect_id') then
      perform public._log_event(c,'synergy','synergy_triggered',jsonb_build_object('consumed',x->'effect_id',
        'saved_gold',case when res->>'free_source'='SB02' and x->>'effect_id'='SB02' then plan->'cost' end),x->>'source_synergy_id');
    end if;
  end loop;
  if res->>'is_tutorial_adjusted'='true' then return; end if;
  snap:=plan#>'{relic,synergy}';
  for sid in select * from jsonb_array_elements_text(snap->'active_ids') loop
    if sid='S06' and res->>'initial_result'='failure' and (res->>'new_combo')::int>0 then
      perform public._log_event(c,'synergy','synergy_triggered',jsonb_build_object('preserved_combo',res->'new_combo'),sid);
    end if;
    continue when sid not in ('S01','S02','S05','S06');
    select coalesce(jsonb_agg(e),'[]') into mods from jsonb_array_elements(snap->'modifiers') e where e->>'synergy_id'<>sid;
    alt:=public._synergy_pre_roll(jsonb_build_object('synergy',snap||jsonb_build_object('modifiers',mods),
      'is_final',res->'is_final','b05_available',(plan->'buffs') ? 'B05','combo_before',b.current_combo,
      'has_r12',(plan#>'{relic,free_sources}') ? 'R12','cost',plan->'cost'));
    continue when alt=plan->'synergy';
    if base is null then
      base:=public._enhance_rule(a.player_id,'enhance_probabilities',b.current_level);
      cfg:=public._enhance_rule(a.player_id,'enhance_config',0);
    end if;
    alt:=public._enhance_probabilities(base,cfg,plan->'relic',alt,plan->'buffs')->'final';
    if alt<>plan#>'{probabilities,final}' then
      select jsonb_object_agg(key,value::numeric-(alt->>key)::numeric) into diff
        from jsonb_each_text(plan#>'{probabilities,final}') where value::numeric<>(alt->>key)::numeric;
      perform public._log_event(c,'synergy','synergy_triggered',jsonb_build_object('rate_delta',diff),sid);
    end if;
  end loop;
end $$;

create function public._log_buffs(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  events jsonb:=coalesce(res->'buff_events','[]')||coalesce(res#>'{auto_action,buff_events}','[]');
  x jsonb; prev jsonb; cur jsonb; info jsonb; tag text; bonus numeric;
  plan jsonb:=c.event_data->'plan'; without_buff jsonb;
begin
  if c.event_type='start_game' then return; end if;
  for x in select * from jsonb_array_elements(events) loop
    tag:=x->>'buff_id';
    select value into prev from jsonb_array_elements(b.destruction_buffs) where value->'instance_id'=x->'instance_id';
    select value into cur from jsonb_array_elements(a.destruction_buffs) where value->'instance_id'=x->'instance_id';
    info:=jsonb_build_object('level',x->'level','instance_id',x->'instance_id','before_uses',x->'before_uses',
      'after_uses',x->'after_uses','reason',x->'reason');
    if x->>'type'='acquire' then
      bonus:=(changes#>>'{codex,growth,buff_bonus}')::numeric;
      perform public._log_event(c,'buff','buff_acquired',info||jsonb_build_object('granted_uses',x->'after_uses',
        'duration_ms',cur->'duration_ms','growth',bonus,'target_level',cur->'target_level'),tag);
    elsif x->>'type'='consume' then
      perform public._log_event(c,'buff','buff_consumed',info,tag);
      perform public._log_event(c,'buff','buff_triggered',info||jsonb_build_object('result',res->'initial_result',
        'level_after',res->'level_after','prevented',res#>>'{protection,source_id}'=tag,
        'extra_levels',case when tag='B06' then greatest(0,(res->>'applied_delta')::int-(res->>'rolled_delta')::int
          -coalesce((c.event_data#>>'{plan,relic,additional_level}')::int,0)) end),tag);
    elsif x->>'type'='end' then
      perform public._log_event(c,'buff',case when x->>'reason' in ('expired','target_reached','used_up')
        then 'buff_expired' else 'buff_removed' end,info||jsonb_build_object(
        'duration_ms',prev->'duration_ms','elapsed_ms',case when x->>'reason'='expired' then prev->'duration_ms' else prev->'elapsed_ms' end),tag);
    end if;
  end loop;
  -- 횟수형 이외의 적용은 확률 변화 또는 실제 일반 성공 상승분으로만 판정한다.
  if res ? 'initial_result' then
    for prev in select * from jsonb_array_elements(b.destruction_buffs) loop
      tag:=prev->>'buff_id';
      if tag='B07' and res->>'initial_result'='success' and (res->>'applied_delta')::int>1 then
        perform public._log_event(c,'buff','buff_triggered',jsonb_build_object('instance_id',prev->'instance_id',
          'level',prev->'level','extra_levels',(res->>'applied_delta')::int-1,'level_after',res->'level_after'),tag);
      elsif tag in ('B02','B04') and (plan->'buffs') ? tag then
        without_buff:=public._enhance_probabilities(
          public._enhance_rule(a.player_id,'enhance_probabilities',b.current_level),
          public._enhance_rule(a.player_id,'enhance_config',0),plan->'relic',plan->'synergy',(plan->'buffs')-tag);
        continue when without_buff->'final'=plan#>'{probabilities,final}';
        select value into cur from jsonb_array_elements(a.destruction_buffs) where value->'instance_id'=prev->'instance_id';
        perform public._log_event(c,'buff','buff_triggered',jsonb_build_object('instance_id',prev->'instance_id',
          'level',prev->'level','elapsed_ms',cur->'elapsed_ms','result',res->'initial_result','level_after',res->'level_after'),tag);
      end if;
    end loop;
  end if;
  if a.ending_phase is not null then
    for prev in select * from jsonb_array_elements(b.destruction_buffs) loop
      if not exists(select from jsonb_array_elements(events) z where z->'instance_id'=prev->'instance_id' and z->>'type'='end') then
        select value into cur from jsonb_array_elements(events) where value->'instance_id'=prev->'instance_id' and value->>'type'='consume';
        perform public._log_event(c,'buff','buff_removed',jsonb_build_object('instance_id',prev->'instance_id',
          'level',prev->'level','reason','run_ended','remaining_uses',coalesce(cur->'after_uses',prev->'remaining_uses'),
          'elapsed_ms',prev->'elapsed_ms'),prev->>'buff_id');
      end if;
    end loop;
  end if;
end $$;

create or replace function public._log_content(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
begin
  if c.event_type='start_game' or a.shop_state is distinct from b.shop_state then
    perform public._log_shop(c,b,a);
  end if;
  if c.event_type<>'load_game' and changes ? 'codex' then
    perform public._log_codex(c,changes->'codex');
  end if;
  if b.relic_state<>'[]' or a.relic_state<>'[]' or b.pending_effects<>'[]' then
    perform public._log_relic(c,b,a,res,changes);
  end if;
  if b.destruction_buffs<>'[]' or a.destruction_buffs<>'[]' or res->>'is_destroyed'='true' then
    perform public._log_buffs(c,b,a,res,changes);
  end if;
end $$;
revoke all on function public._log_book(text, uuid) from public, anon, authenticated;
revoke all on function public._log_codex(public.game_events, jsonb) from public, anon, authenticated;
revoke all on function public._log_shop(public.game_events, public.game_saves, public.game_saves) from public, anon, authenticated;
revoke all on function public._log_relic(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
revoke all on function public._log_buffs(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
revoke all on function public._log_content(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
