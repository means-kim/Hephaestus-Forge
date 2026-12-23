-- ANA-12. 새 장비가 이미 파괴 단계에 도달했다면 100% 복구도 0회·0G·0ms다.
-- 20261223140000_log_enhance.sql 이후의 신규 파괴에 적용한다. 과거 기록은 소급 변경하지 않는다.
create or replace function public._log_enhance(c public.game_events, b public.game_saves, a public.game_saves, res jsonb, changes jsonb)
returns void language plpgsql set search_path = '' as $$
declare
  plan jsonb:=c.event_data->'plan'; steps jsonb:=plan#>'{probabilities,steps}'; rates jsonb:=plan#>'{probabilities,final}';
  eq jsonb:=b.equipment_state; lv int:=(res->>'level_after')::int; point int; data jsonb;
  failed boolean:=(res->>'is_destroyed')::boolean; protected boolean:=res#>>'{protection,source_id}' is not null;
  ended boolean:=a.ending_phase is not null or c.event_type='replaced'; initial int;
  immediate boolean;
  zero_detail constant jsonb:='{"attempts":0,"gold":0,"ms":0}';
  tutorial boolean:=coalesce((res->>'is_tutorial_adjusted')::boolean,false);
begin
  if c.event_type not in ('enhance_equipment','enhance_final') then
    if ended or c.event_type in ('run_suspend','run_interrupted') then perform public._log_recovery(c,'{}',ended); end if;
    return;
  end if;
  if tutorial then rates:='{"success":1,"great_success":0,"failure":0,"slip":0,"great_failure":0,"destroy":0}'; end if;
  insert into public.enhancement_logs(event_id,request_id,analytics_player_id,run_id,event_sequence,event_source,
    occurred_at,elapsed_ms,active_ms,is_test,attempt_number,equipment_instance_id,equipment_id,initial_level,
    level_before,level_after,level_delta,gold_before,gold_after,base_cost,actual_cost,is_free,free_source,
    combo_before,combo_after,initial_result,final_result,destruction_protected,drop_protected,is_final,is_tutorial,
    highest_level,base_probabilities,final_probabilities,active_effects,triggered_effects,probability_modifiers)
  select c.event_id,c.request_id,c.analytics_player_id,c.run_id,nextval('public.analytics_server_sequence'),'server',
    c.occurred_at,c.elapsed_ms,c.active_ms,c.is_test,(r.run_statistics->>'attempt_count')::bigint,
    (eq->>'instance_id')::uuid,eq->>'equipment_id',(eq->>'initial_level')::int,b.current_level,lv,(res->>'applied_delta')::int,
    b.current_gold,b.current_gold-(res->>'actual_cost')::bigint+(res->>'refund_gold')::bigint,
    (public._enhance_rule(b.player_id,'enhance_costs',b.current_level)->>'cost')::bigint,(res->>'actual_cost')::bigint,
    (res->>'is_free')::boolean,res->>'free_source',b.current_combo,(res->>'new_combo')::int,res->>'initial_result',res->>'final_result',
    protected and res->>'initial_result'='destroy',protected and res->>'initial_result' in ('slip','great_failure'),
    (res->>'is_final')::boolean,tutorial,a.highest_level,(steps->0)-'stage',rates,
    jsonb_build_object('relics',jsonb_path_query_array(b.relic_state,'$[*].relic_id'),
      'synergies',plan#>'{relic,synergy,active_ids}','buffs',public._log_buff_set(b.destruction_buffs)),
    jsonb_build_object('protection',res->'protection','synergy',res#>'{synergy_changes,consumed}',
      'relic',res#>'{relic_changes,events}','buffs',plan#>'{probabilities,used_buff_ids}'),
    jsonb_build_object('steps',steps,'guaranteed_great',(rates->>'great_success')::numeric=1,
      'guaranteed_full',(rates->>'success')::numeric+(rates->>'great_success')::numeric=1)
    from public.game_runs r where r.run_id=c.run_id;

  if lv>b.current_level then
    data:=jsonb_build_object('equipment_id',eq->'instance_id','level_after',lv);
    for point in select generate_series((b.current_level/5+1)*5,lv,5) loop
      perform public._log_event(c,'equipment','equipment_evolved',data||jsonb_build_object('level',point,
        'first',point>(eq->>'highest_level')::int),point::text);
    end loop;
    foreach point in array array[5,15,30,50,75,99,100] loop
      if b.highest_level<point and lv>=point then
        perform public._log_event(c,'equipment','milestone_reached',data||jsonb_build_object('level',point),point::text);
      end if;
    end loop;
  end if;
  -- 선행 파괴만 갱신한다. 이번 파괴는 자기 자신의 재시도가 아니다.
  -- 지급과 동시에 복구한 건은 복구 집계가 닫혀도 첫 재강화 시각은 따로 남긴다.
  update public.destruction_logs set first_retry_ms=greatest(0,c.elapsed_ms-elapsed_ms)
    where run_id=c.run_id and analytics_player_id=c.analytics_player_id and first_retry_ms is null
      and recovery_status='recovered' and recovery_100_ms=0 and new_initial_level>=destroyed_level;
  perform public._log_recovery(c,res,ended);
  if failed then
    initial:=(a.equipment_state->>'initial_level')::int;
    immediate:=initial>=b.current_level;
    insert into public.destruction_logs(event_id,analytics_player_id,run_id,event_sequence,event_source,occurred_at,
      elapsed_ms,active_ms,is_test,equipment_instance_id,destroyed_level,equipment_grade,highest_level,gold_at_destruction,
      ether_at_destruction,active_relics,active_synergies,previous_buffs,reward_buffs,new_initial_level,inherited,
      recovery_status,recovery_details,recovery_50_ms,recovery_80_ms,recovery_100_ms)
    values(gen_random_uuid(),c.analytics_player_id,c.run_id,nextval('public.analytics_server_sequence'),'server',c.occurred_at,
      c.elapsed_ms,c.active_ms,c.is_test,(eq->>'instance_id')::uuid,b.current_level,public._log_grade(c.run_id,b.current_level),
      b.highest_level,a.current_gold,a.current_ether,jsonb_path_query_array(b.relic_state,'$[*].relic_id'),
      plan#>'{relic,synergy,active_ids}',public._log_buff_set(b.destruction_buffs),
      public._log_buff_set(coalesce(changes#>'{buffs,destruction_buffs}',a.destruction_buffs)),initial,
      res->>'inherited_level' is not null,case when immediate then 'recovered' when ended then 'ended' else 'recovering' end,
      jsonb_strip_nulls(jsonb_build_object('attempt_event_id',c.event_id,
        'end_reason',case when ended then 'game_over' end,
        '50',case when initial>=b.current_level/2 then zero_detail end,
        '80',case when initial>=b.current_level*8/10 then zero_detail end,
        '100',case when immediate then zero_detail end)),
      case when initial>=b.current_level/2 then 0 end,case when initial>=b.current_level*8/10 then 0 end,
      case when immediate then 0 end);
  end if;
end $$;
revoke all on function public._log_enhance(public.game_events, public.game_saves, public.game_saves, jsonb, jsonb) from public, anon, authenticated;
