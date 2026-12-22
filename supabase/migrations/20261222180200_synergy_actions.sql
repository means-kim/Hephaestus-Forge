-- 행동 시작 스냅샷만 읽는다. 난수, 차감, 지급은 없다.
create function public._synergy_pre_roll(p_context jsonb) returns jsonb
language plpgsql immutable set search_path = '' as $$
declare
  snap jsonb := p_context->'synergy';
  final_action boolean := coalesce((p_context->>'is_final')::boolean,false);
  b05 boolean := coalesce((p_context->>'b05_available')::boolean,false);
  combo int := greatest(0,(p_context->>'combo_before')::int);
  guaranteed boolean := not final_action and (snap->'pending') @> '[{"effect_id":"SB04"}]';
  free boolean := false;
  used jsonb := '[]';
  bonus numeric := 0;
  great_bonus numeric := 0;
  break_bonus numeric := 0;
  cap numeric;
  e jsonb;
  v numeric;
begin
  for e in select value from jsonb_array_elements(snap->'modifiers') loop
    if final_action and not (e->>'applies_to_final')::boolean then continue; end if;
    v := (e->>'value')::numeric;
    case e->>'effect_type'
      when 'success_rate_bonus' then bonus := bonus + v;
      when 'max_success_rate_override' then cap := v;
      when 'great_success_rate_bonus' then great_bonus := great_bonus + v;
      when 'break_rate_bonus' then break_bonus := break_bonus + v;
      when 'combo_success_bonus' then
        bonus := bonus + least((e->>'max_value')::numeric, (combo / (e->>'interval')::int) * v);
      else continue;
    end case;
  end loop;

  if not final_action then
    for e in select value from jsonb_array_elements(snap->'pending') order by value->>'effect_id' loop
      case e->>'effect_id'
        when 'SB01' then
          if guaranteed then continue; end if;
          great_bonus := great_bonus + (e->>'value')::numeric;
        when 'SB02' then
          if coalesce((p_context->>'has_r12')::boolean,false)
             or coalesce((p_context->>'cost')::bigint,0)<=0 then continue; end if;
          free := true;
        when 'SB03' then
          if guaranteed or b05 then continue; end if;
          bonus := bonus + (e->>'value')::numeric;
        when 'SB04' then null;
        else continue;
      end case;
      used := used || jsonb_build_array(e->>'effect_id');
    end loop;
  end if;
  -- null은 강화 규칙의 기본 상한을 유지한다는 뜻이다.
  return jsonb_build_object('use_effects',used,'is_guaranteed_great',guaranteed,'is_free',free,
    'success_add',bonus,'great_success_add',great_bonus,'break_add',break_bonus,'max_success_rate_override',cap);
end $$;
revoke all on function public._synergy_pre_roll(jsonb) from public, anon, authenticated;

-- 판정은 실제 강화에서 한 번만 한다. commit에서 S03을 재추첨하지 않는다.
create function public._synergy_resolve(p_context jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  effects jsonb := p_context#>'{synergy,modifiers}';
  final_action boolean := coalesce((p_context->>'is_final')::boolean,false);
  outcome text := p_context->>'result';
  combo int := greatest(0,(p_context->>'combo_before')::int);
  protection text := case when (p_context#>>'{protection,protected}')::boolean
    then p_context#>>'{protection,type}' end;
  blocked boolean := false;
  s04 boolean := false;
  preserve_use boolean := false;
  inherited int;
  keep_ratio numeric := 0;
  awards jsonb := '[]';
  e jsonb;
begin
  if outcome is null or outcome not in ('success','great_success','failure','slip','great_failure','destroy') then
    raise exception using errcode='P0001',message='INVALID_REQUEST';
  end if;
  if not final_action and outcome in ('slip','great_failure') and protection is distinct from 'replace_drop' then
    blocked := coalesce(protection='drop_nullify',false)
      or coalesce(p_context->>'drop_source' in ('B08','R16'),false);
    s04 := not blocked and effects @> '[{"effect_type":"prevent_drop"}]';
    blocked := blocked or s04;
  end if;
  for e in select value from jsonb_array_elements(effects) loop
    if e->>'effect_type'='inherit_level' and outcome='destroy' and protection is null
        and (p_context->>'is_real_break')::boolean then
      if p_context->>'level_before' is null or p_context->>'base_initial_level' is null then
        raise exception using errcode='P0001',message='INVALID_REQUEST';
      end if;
      inherited := least((e->>'max_value')::int, greatest((p_context->>'base_initial_level')::int,
        floor((p_context->>'level_before')::int * (e->>'value')::numeric)::int));
      awards := awards || '["SB04"]'::jsonb;
    end if;
    if final_action then continue; end if;
    case e->>'effect_type'
      when 'preserve_combo' then keep_ratio := (e->>'value')::numeric;
      when 'preserve_protection' then
        if outcome='destroy' and protection='full' and p_context#>>'{protection,relic_id}' in ('R11','R18') then
          preserve_use := random() < (e->>'value')::numeric;
          awards := awards || '["SB02"]'::jsonb;
        end if;
      when 'next_great_success_bonus' then
        if outcome='great_success' then awards := awards || '["SB01"]'::jsonb; end if;
      when 'next_success_bonus' then
        if s04 then awards := awards || '["SB03"]'::jsonb; end if;
      else continue;
    end case;
  end loop;
  return jsonb_build_object('drop_prevented',blocked,'preserve_protection',preserve_use,
    'inherited_level',inherited,'grant_ids',awards,'combo_after',case
      when outcome='great_success' then combo+2
      when outcome='success' then combo+1
      when protection='full' or blocked then combo
      when outcome='failure' then floor(combo * keep_ratio)::int
      else 0 end);
end $$;
revoke all on function public._synergy_resolve(jsonb) from public, anon, authenticated;

-- 소비와 지급은 같은 저장 행을 잠그고 처리한다. 이전 판정의 획득 순번으로 새 효과를 지울 수 없다.
create function public._synergy_commit(p_user uuid, p_context jsonb) returns jsonb
language plpgsql set search_path = '' as $$
declare
  snap jsonb := p_context->'synergy';
  used jsonb := public._synergy_pre_roll(p_context)->'use_effects';
  awards jsonb := p_context#>'{resolution,grant_ids}';
  save_row public.game_saves;
  kept jsonb := '[]';
  consumed jsonb := '[]';
  granted jsonb := '[]';
  seq bigint;
  e jsonb;
  entry jsonb;
  key_id text;
  equipment uuid;
begin
  select * into save_row from public.game_saves where player_id=p_user for update;
  if not found or jsonb_typeof(awards) is distinct from 'array' then
    raise exception using errcode='P0001',message='INVALID_REQUEST';
  end if;
  seq := coalesce((save_row.play_state->>'effect_order')::bigint,0);
  for entry in select value from jsonb_array_elements(save_row.pending_effects) loop
    key_id := entry->>'effect_id';
    if used ? key_id then
      if not (snap->'pending') @> jsonb_build_array(entry) then
        raise exception using errcode='P0001',message='INVALID_GAME_STATE';
      end if;
      consumed := consumed || jsonb_build_array(key_id);
    elsif not (awards ? key_id) then
      kept := kept || entry;
    end if;
  end loop;
  if not consumed @> used then raise exception using errcode='P0001',message='INVALID_GAME_STATE'; end if;

  for e in select value from jsonb_array_elements(snap->'modifiers')
      where awards ? (value->>'pending_effect_id') order by (value->>'id')::int
  loop
    key_id := e->>'pending_effect_id';
    equipment := null;
    if key_id='SB04' then
      equipment := (p_context->>'new_equipment_id')::uuid;
      if equipment is null or equipment is distinct from (save_row.equipment_state->>'instance_id')::uuid then
        raise exception using errcode='P0001',message='INVALID_EQUIPMENT';
      end if;
    end if;
    seq := seq+1;
    entry := jsonb_build_object('effect_id',key_id,'source_synergy_id',e->>'synergy_id',
      'effect_type',e->>'effect_type','value',e->'value','remaining_uses',1,
      'owner_type',case when equipment is null then 'player' else 'equipment' end,
      'equipment_instance_id',equipment,'granted_at',now(),'acquired_order',seq);
    granted := granted || entry;
  end loop;
  if jsonb_array_length(granted) <> jsonb_array_length(awards) then
    raise exception using errcode='P0001',message='INVALID_GAME_STATE';
  end if;
  if consumed <> '[]' or granted <> '[]' then
    update public.game_saves set pending_effects=kept || granted,
      play_state=jsonb_set(play_state,'{effect_order}',to_jsonb(seq)) where player_id=p_user;
  end if;
  return jsonb_build_object('consumed',consumed,'granted',granted,'pending_effects',kept || granted);
end $$;
revoke all on function public._synergy_commit(uuid, jsonb) from public, anon, authenticated;

create function public._synergy_apply(p_user uuid, p_phase text, p_context jsonb) returns jsonb
language plpgsql set search_path = '' as $$
begin
  if jsonb_typeof(p_context#>'{synergy,modifiers}') is distinct from 'array'
    or jsonb_typeof(p_context#>'{synergy,pending}') is distinct from 'array' then
    raise exception using errcode='P0001',message='INVALID_REQUEST';
  end if;
  case p_phase
    when 'pre_roll' then return public._synergy_pre_roll(p_context);
    when 'resolve' then return public._synergy_resolve(p_context);
    when 'commit' then return public._synergy_commit(p_user,p_context);
    else raise exception using errcode='P0001',message='INVALID_REQUEST';
  end case;
end $$;
revoke all on function public._synergy_apply(uuid, text, jsonb) from public, anon, authenticated;
