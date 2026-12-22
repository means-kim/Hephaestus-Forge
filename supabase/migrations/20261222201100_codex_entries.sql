-- 공통 요청이 잠근 사용자만 처리한다. 타이틀에서는 활성 버전, 회차에서는 고정 버전이다.
create function public._codex_rules(p_user uuid, p_content text) returns setof jsonb
language sql stable set search_path = '' as $$
  select b.rule_data from public.balance_rules b where b.system_type='codex' and b.content_id=p_content
    and b.balance_version_id=coalesce(
      (select r.balance_version_id from public.game_saves s join public.game_runs r using(player_id,run_id)
        where s.player_id=p_user),
      (select balance_version_id from public.balance_versions where is_active))
    order by b.rule_level;
$$;
revoke all on function public._codex_rules(uuid, text) from public, anon, authenticated;

-- 신규 ID만 반환한다. 최초 +0은 새 회차 초기화에서만 명시적으로 요청한다.
create function public._codex_register_equipment(p_user uuid, p_before int, p_initial int, p_final int, p_start boolean)
returns text[] language plpgsql set search_path = '' as $$
declare
  added text[];
begin
  if num_nulls(p_before,p_initial,p_final,p_start)>0 or p_before not between 0 and 100
    or p_initial not between 0 and 100 or p_final not between 0 and 100
    or (p_start and greatest(p_before,p_initial,p_final)<>0) then raise exception 'INVALID_REQUEST'; end if;
  with inserted as (
    insert into public.codex_entries(player_id,category,content_id,status,is_new)
      select p_user,'equipment',d->>'content_id','registered',true from public._codex_rules(p_user,'codex_items') d
      where d->>'category'='equipment' and case when p_start then d->>'content_id'='EQ-001'
        else (d->>'required_level')::int between greatest(p_before,p_initial)+1 and p_final end
      on conflict(player_id,content_id) do nothing returning content_id
  ) select array(select content_id from inserted order by content_id) into added;
  return added;
end $$;
revoke all on function public._codex_register_equipment(uuid, int, int, int, boolean) from public, anon, authenticated;

-- 최종 저장된 상품을 다시 읽어 폐기 후보가 섞이지 않게 한다.
create function public._codex_discover_relics(p_user uuid) returns text[]
language sql set search_path = '' as $$
  with inserted as (
    insert into public.codex_entries(player_id,category,content_id,status)
      select p_user,'relic',d->>'content_id','discovered' from public._codex_rules(p_user,'codex_items') d
      join public.game_saves s on s.player_id=p_user
      where d->>'category'='relic' and (s.shop_state->'products') @>
        jsonb_build_array(jsonb_build_object('relic_id',d->>'content_id'))
      on conflict(player_id,content_id) do nothing returning content_id
  ) select array(select content_id from inserted order by content_id);
$$;
revoke all on function public._codex_discover_relics(uuid) from public, anon, authenticated;

-- 시너지 등록은 _synergy_record가 끝냈으므로 최초 완성 ID만 연출 목록에 합친다.
create function public._codex_register_purchase(p_user uuid, p_relic_id text, p_synergy jsonb) returns text[]
language plpgsql set search_path = '' as $$
declare
  added text[] := '{}';
begin
  if not exists (select from public.game_saves s, public._codex_rules(p_user,'codex_items') d
      where s.player_id=p_user and d->>'category'='relic' and d->>'content_id'=p_relic_id
        and s.relic_state @> jsonb_build_array(jsonb_build_object('relic_id',p_relic_id))) then
    raise exception 'INVALID_RELIC';
  end if;
  insert into public.codex_entries as c(player_id,category,content_id,status,is_new)
    values(p_user,'relic',p_relic_id,'registered',true)
    on conflict(player_id,content_id) do update set status='registered',is_new=true,updated_at=now()
      where c.status='discovered';
  if found then added := array[p_relic_id]; end if;
  return added || array(select a->>'synergy_id' from jsonb_array_elements(p_synergy->'activated') a
    where a->>'tier'='first_completion' order by a->>'synergy_id');
end $$;
revoke all on function public._codex_register_purchase(uuid, text, jsonb) from public, anon, authenticated;

-- _buff_generate의 추첨 목록과 드롭 규칙의 레벨을 전달한다. 중복 레벨은 NEW를 다시 켜지 않는다.
create function public._codex_register_buffs(p_user uuid, p_drawn jsonb, p_level int) returns text[]
language plpgsql set search_path = '' as $$
declare
  added text[] := '{}';
  id text;
begin
  if jsonb_typeof(p_drawn) is distinct from 'array' or p_level is null or p_level not between 1 and 5 then
    raise exception 'INVALID_REQUEST';
  end if;
  for id in select distinct x->>'buff_id' from jsonb_array_elements(p_drawn) x order by 1 loop
    if not exists (select from public._codex_rules(p_user,'codex_items') d
        where d->>'category'='buff' and d->>'content_id'=id) then raise exception 'INVALID_REQUEST'; end if;
    insert into public.codex_entries(player_id,category,content_id,status,is_new,acquired_levels,highest_level)
      values(p_user,'buff',id,'registered',true,jsonb_build_array(p_level),p_level)
      on conflict(player_id,content_id) do nothing;
    if found then
      added := array_append(added,id);
    else
      update public.codex_entries c set highest_level=greatest(c.highest_level,p_level),updated_at=now(),
        acquired_levels=(select jsonb_agg(v order by v) from jsonb_array_elements(c.acquired_levels || to_jsonb(p_level)) v)
        where c.player_id=p_user and c.content_id=id and not c.acquired_levels @> jsonb_build_array(p_level);
    end if;
  end loop;
  return added;
end $$;
revoke all on function public._codex_register_buffs(uuid, jsonb, int) from public, anon, authenticated;
