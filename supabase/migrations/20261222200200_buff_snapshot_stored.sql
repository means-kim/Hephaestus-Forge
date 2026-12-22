-- BUF-09·SEL-13: 보관 장비에 남은 SB04를 STORED 사유로 함께 돌려준다
--
-- 보관 장비를 팔 때 사라질 효과를 확인창에 표시하려면 클라이언트가 알아야 한다. 다음 강화에는 쓸 수 없으므로 버프 화면에는 표시하지 않는다.

create or replace function public._buff_snapshot(p_user uuid) returns jsonb
language sql stable security definer set search_path = '' as $$
  with save as (select g.*, g.equipment_state ->> 'instance_id' as active_id, coalesce((g.equipment_state ->> 'current_level')::integer = 99, false) as is_final,
      a.pending, a.pending @> '[{"effect_id": "SB04"}]' as has_great, g.destruction_buffs @> '[{"buff_id": "B05"}]' as has_success
    from public.game_saves g cross join lateral (select public._synergy_active(p_user) -> 'pending') a (pending)
    where g.player_id = p_user),
  effects as (
    select 'destruction' as source_type, b ->> 'buff_id' as source_id, b ->> 'instance_id' as instance_id, b -> 'level' as level,
        b -> 'remaining_uses' as remaining_uses, (b ->> 'duration_ms')::integer as duration_ms, (b ->> 'elapsed_ms')::integer as elapsed_ms,
        b -> 'target_level' as target_level, b ->> 'equipment_instance_id' as equipment_instance_id, (b ->> 'acquired_order')::bigint as acquired_order
      from save, jsonb_array_elements(save.destruction_buffs) b
    union all select 'synergy', p ->> 'effect_id', null, null, p -> 'remaining_uses', null, null, null, p ->> 'equipment_instance_id', (p ->> 'acquired_order')::bigint
      from save, jsonb_array_elements(save.pending) p
    union all select 'synergy', 'SB04', null, null, p -> 'remaining_uses', null, null, null, p ->> 'equipment_instance_id', (p ->> 'acquired_order')::bigint
      from save, jsonb_array_elements(save.pending_effects) p, jsonb_array_elements(save.inventory_state) e
      where p ->> 'effect_id' = 'SB04' and p ->> 'equipment_instance_id' = e ->> 'instance_id' and (p ->> 'remaining_uses')::integer > 0
    union all select 'relic', r ->> 'relic_id', null, null, r -> 'free_stock', null, null, null, null, (r ->> 'free_stock_order')::bigint
      from save, jsonb_array_elements(save.relic_state) r where r ->> 'relic_id' = 'R12' and (r ->> 'free_stock')::integer > 0),
  judged as (select e.*, case
      when e.source_id = 'SB04' and e.equipment_instance_id <> s.active_id then 'STORED'
      when s.is_final then case when e.source_id not in ('B01', 'B03') then 'FINAL_ENHANCE' end
      when s.has_great and e.source_id not in ('SB04', 'SB02', 'B06', 'R12') then 'REPLACED'
      when s.has_success and e.source_id in ('B01', 'B03', 'B04', 'B08', 'SB03') then 'REPLACED' end as reason
    from effects e cross join save s)
  select coalesce(jsonb_agg(jsonb_build_object('source_type', j.source_type, 'source_id', j.source_id, 'instance_id', j.instance_id, 'level', j.level,
      'remaining_uses', j.remaining_uses, 'duration_ms', j.duration_ms, 'remaining_ms', j.duration_ms - j.elapsed_ms, 'target_level', j.target_level,
      'equipment_instance_id', j.equipment_instance_id, 'acquired_order', j.acquired_order, 'applicable', j.reason is null, 'reason', j.reason)
      order by j.acquired_order, j.source_id), '[]')
    from judged j;
$$;
