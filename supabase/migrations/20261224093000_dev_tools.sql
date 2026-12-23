-- SAV-27. 사용자 승인 후에만 적용한다. 개발자 지정이나 계정 권한 변경은 하지 않는다.
-- 일반 RPC와 같은 계정 잠금 안에서 이전 분석 기록도 회차 단위로 제외한다.
create function public._dev_mark_run(u uuid, rid uuid) returns void
language plpgsql set search_path = '' as $$
declare t text;
begin
  update public.game_runs set is_test=true
    where player_id=u and run_id=rid and status='in_progress' and not is_test;
  if found then
    foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs',
        'game_events','network_logs','error_logs'] loop
      execute format('update public.%I set is_test=true where run_id=$1 and not is_test',t) using rid;
    end loop;
  end if;
end $$;
revoke all on function public._dev_mark_run(uuid,uuid) from public,anon,authenticated;

-- 특정 버프를 같은 종류의 기존 인스턴스와 교체한다. 다른 종류를 밀어내지 않는다.
create function public._dev_buff(u uuid, id text, lv int) returns void
language plpgsql set search_path = '' as $$
declare
  g public.game_saves;
  rule jsonb;
  items jsonb;
  seq bigint;
  target int;
  growth numeric;
  uses int;
begin
  select * into strict g from public.game_saves where player_id=u;
  select x into rule from public._buff_rules(u,'buff_levels') x
    where x->>'buff_id'=id and (x->>'level')::int=lv;
  if not found then raise exception 'INVALID_REQUEST'; end if;
  select coalesce(jsonb_agg(x order by n),'[]') into items
    from jsonb_array_elements(g.destruction_buffs) with ordinality a(x,n) where x->>'buff_id'<>id;
  if jsonb_array_length(items)>=4 then raise exception 'INVALID_GAME_STATE'; end if;
  if id='B07' then
    select floor(99*(x->>'target_level_ratio')::numeric) into strict target from public._buff_rules(u,'buff_config') x;
    if g.current_level>=target then raise exception 'INVALID_GAME_STATE'; end if;
  end if;
  growth:=(public._codex_growth(u)->>'buff_bonus')::numeric;
  uses:=round((rule->>'uses')::numeric*(1+growth));
  seq:=coalesce((g.play_state->>'effect_order')::bigint,0)+1;
  update public.game_saves set play_state=play_state||jsonb_build_object('effect_order',seq),
    destruction_buffs=items||jsonb_strip_nulls(jsonb_build_object(
      'buff_id',id,'level',lv,'instance_id',gen_random_uuid(),'acquired_order',seq,'granted_at',now(),
      'granted_uses',uses,'remaining_uses',uses,'target_level',target,
      'duration_ms',round((rule->>'duration_ms')::numeric*(1+growth)),
      'elapsed_ms',case when id='B02' then 0 end,
      'equipment_instance_id',case when id in ('B04','B07') then g.equipment_state->'instance_id' end))
    where player_id=u;
end $$;
revoke all on function public._dev_buff(uuid,text,int) from public,anon,authenticated;

create function public._handle_dev_tools(u uuid, rid uuid, payload jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  cmd text:=payload->>'action';
  arg text:=payload->>'value';
  g public.game_saves;
  eq uuid;
  lv int;
  ids text[];
  item text;
  amount bigint;
  rates jsonb;
  judged jsonb;
  result jsonb:=jsonb_build_object('action',cmd,'is_test',true);
  changes jsonb;
begin
  if u is distinct from auth.uid() or not exists
    (select from public.profiles where player_id=u and is_developer) then raise exception 'ACCESS_DENIED'; end if;
  select * into strict g from public.game_saves where player_id=u and run_id=rid;
  eq:=(g.equipment_state->>'instance_id')::uuid;
  perform public._dev_mark_run(u,rid);
  case
    when cmd in ('gold','ether') then
      if (arg ~ '^[1-9][0-9]{0,10}$') is not true then raise exception 'INVALID_REQUEST'; end if;
      amount:=arg::bigint;
      if amount>(public._currency_config(rid)->>('max_'||cmd))::bigint then raise exception 'INVALID_REQUEST'; end if;
      result:=result||jsonb_build_object('grant',public._currency_earn(u,cmd,amount,'initial_reward'));
    when cmd in ('level','equipment','force','ending') then
      if cmd='equipment' then
        select (d->>'required_level')::int into lv from public._codex_rules(u,'codex_items') d
          where d->>'category'='equipment' and d->>'content_id'=arg;
        if lv is null or lv not between 0 and 99 then raise exception 'INVALID_EQUIPMENT'; end if;
        perform public._buff_on_equipment_left(u,eq);
        perform public._synergy_remove_equipment(u,eq);
        perform public._equipment_delete(u,array[eq]);
        perform public._equipment_create(u,0);
        select * into strict g from public.game_saves where player_id=u;
        eq:=(g.equipment_state->>'instance_id')::uuid;
      elsif cmd='level' then
        if (arg ~ '^[0-9]{1,2}$') is not true then raise exception 'INVALID_REQUEST'; end if;
        lv:=arg::int;
      elsif cmd='force' then
        -- 판정용 복사본에서만 결과를 고정한다. 실제 비용 결제와 자동 판매는 하지 않는다.
        if (arg in ('great_success','success','failure','slip','great_failure')) is not true
            or g.current_level=99 then raise exception 'INVALID_REQUEST'; end if;
        select jsonb_object_agg(k,(k=arg)::int) into rates from
          unnest(array['great_success','success','failure','slip','great_failure','destroy']) k;
        judged:=public._enhance_judge(u,jsonb_set(public._enhance_plan(u,true),
          '{probabilities,final}',rates),g.current_combo);
        lv:=(judged->>'level_after')::int;
        result:=result||jsonb_build_object('judgment',judged);
      else
        lv:=99;
      end if;
      perform public._equipment_apply_enhance(u,eq,g.current_level,lv);
      perform public._enhance_reset_combo(u);
      perform public._buff_consume(u,array[]::uuid[],lv);
      if cmd='force' then
        perform public._run_record_enhance(u,lv,(judged#>>'{resolution,combo_after}')::int,arg,false,false);
      elsif cmd='ending' then
        perform public._equipment_apply_enhance(u,eq,99,100);
        perform public._codex_finalize(u,public._codex_register_equipment(u,99,0,100,false));
        perform public._run_record_enhance(u,100,0,'success',false,true);
        perform public._run_finish(u,'cleared');
      end if;
    when cmd='destroy' then
      result:=result||public._enhance_replace_broken(u,g.equipment_state,null,
        (public._synergy_active(u)->'active_ids') ? 'S04');
      perform public._enhance_reset_combo(u);
      perform public._run_record_enhance(u,g.current_level,0,'destroy',true,g.current_level=99);
    when cmd in ('relic','synergy') then
      if cmd='synergy' then
        select array(select jsonb_array_elements_text(b.rule_data->'required_relic_ids')) into ids
          from public.balance_rules b join public.game_runs r using(balance_version_id)
          where r.run_id=rid and b.system_type='synergy' and b.content_id='synergies' and b.rule_data->>'synergy_id'=arg;
        if cardinality(ids) is distinct from 3 then raise exception 'INVALID_REQUEST'; end if;
      else
        ids:=array[arg];
      end if;
      foreach item in array ids loop
        if not exists(select from public.game_saves s,jsonb_array_elements(s.relic_state) x
            where s.player_id=u and x->>'relic_id'=item) then
          perform public._relic_equip(u,item,null,0);
        end if;
      end loop;
    when cmd='buff' then
      if (arg ~ '^B0[1-8]:[1-5]$') is not true then raise exception 'INVALID_REQUEST'; end if;
      perform public._dev_buff(u,split_part(arg,':',1),split_part(arg,':',2)::int);
    when cmd='codex' then
      insert into public.codex_entries(player_id,category,content_id,status,is_new,highest_level,acquired_levels)
        select u,d->>'category',d->>'content_id','registered',true,
          case when d->>'category'='buff' then 5 end,
          case when d->>'category'='buff' then '[1,2,3,4,5]'::jsonb else '[]'::jsonb end
        from public._codex_rules(u,'codex_items') d
        on conflict(player_id,content_id) do update set status='registered',is_new=true,
          highest_level=excluded.highest_level,acquired_levels=excluded.acquired_levels;
      perform public._codex_finalize(u,array[]::text[]);
    when cmd='game_over' then
      perform public._run_finish(u,'game_over');
    else raise exception 'INVALID_REQUEST';
  end case;
  if cmd in ('game_over','ending') then
    result:=result||jsonb_build_object('run_result',public._run_report(u));
    changes:=public._equipment_snapshot(u)||jsonb_build_object('enhance',jsonb_build_object('preview',null),
      'buffs',public._buff_snapshot(u),'codex',public._codex_snapshot(u));
  else
    changes:=public._run_state(u);
  end if;
  return jsonb_build_object('result',result,'state_changes',changes);
end $$;
revoke all on function public._handle_dev_tools(uuid,uuid,jsonb) from public,anon,authenticated;

create function public.dev_tools(p_request_id uuid,p_run_id uuid,p_session_id uuid,p_expected_version bigint,p_payload jsonb)
returns jsonb language plpgsql security definer set search_path = '' as $$
declare
  u uuid:=auth.uid();
  cmd text:=p_payload->>'action';
  code text;
  g public.game_saves;
  data jsonb;
begin
  -- 캐시된 성공 응답도 권한 회수 후에는 다시 내주지 않는다.
  perform 1 from public.profiles where player_id=u and is_developer for update;
  if not found then return public._error_response(p_request_id,'ACCESS_DENIED',null); end if;
  code:=public._session_error(p_session_id);
  if code is not null then return public._error_response(p_request_id,code,null); end if;
  if p_request_id is null or jsonb_typeof(p_payload) is distinct from 'object'
      or jsonb_typeof(p_payload->'action') is distinct from 'string' or length(cmd)>16
      or (p_payload ? 'value' and jsonb_typeof(p_payload->'value') is distinct from 'string')
      or p_payload - 'action' - 'value' <> '{}' or length(coalesce(p_payload->>'value',''))>32 then
    return public._error_response(p_request_id,'INVALID_REQUEST',null);
  end if;
  -- 타이틀에서 기존 초기화 경고만 연다. 실제 초기화는 별도 확인값이 필요한 reset_game_data가 맡는다.
  if cmd='reset' then
    return jsonb_build_object('success',true,'request_id',p_request_id,'save_version',null,
      'result','{"action":"reset","data":{"open_reset_confirmation":true}}'::jsonb,'state_changes','{}'::jsonb);
  end if;
  if cmd in ('save','probability','requests') then
    select * into g from public.game_saves where player_id=u and run_id=p_run_id;
    if not found or not exists(select from public.game_runs where player_id=u and run_id=p_run_id and status='in_progress') then
      return public._error_response(p_request_id,'INVALID_GAME_STATE',null);
    end if;
    if g.save_version is distinct from p_expected_version then
      return public._error_response(p_request_id,'VERSION_CONFLICT',g.save_version);
    end if;
    case cmd
      when 'save' then data:=to_jsonb(g)-'player_id';
      when 'probability' then data:=public._enhance_plan(u,true);
      when 'requests' then
        select coalesce(jsonb_agg(x),'[]') into data from (
          select request_type,processed_at,save_version,response_data->'error_code' as error_code
          from public.processed_requests where player_id=u and run_id=p_run_id
          order by processed_at desc,save_version desc limit 20) x;

    end case;
    return jsonb_build_object('success',true,'request_id',p_request_id,'save_version',g.save_version,
      'result',jsonb_build_object('action',cmd,'data',data),'state_changes','{}'::jsonb);
  end if;
  return public._run_request('dev_tools',true,p_request_id,p_run_id,p_session_id,p_expected_version,p_payload);
end $$;
revoke all on function public.dev_tools(uuid,uuid,uuid,bigint,jsonb) from public,anon,authenticated;
grant execute on function public.dev_tools(uuid,uuid,uuid,bigint,jsonb) to authenticated;