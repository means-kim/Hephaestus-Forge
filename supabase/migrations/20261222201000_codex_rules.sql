-- CDX-02. 기존 항목의 명칭과 수치는 각 기능의 같은 버전에서 읽는다.
insert into public.balance_rules(balance_version_id,system_type,content_id,rule_level,rule_data) values
  ('0.1.0','codex','codex_config',0,'{"equipment_target":21,"relic_target":20,"synergy_target":6,"buff_target":8,"equipment_gold":300,"complete_gold":2000,"synergy_ether":1,"synergy_completion_ether":2,"relic_refresh":1,"complete_refresh":1,"buff_bonus":0.025,"buff_completion_bonus":0.05,"rare_cap":0.1,"legendary_cap":0.05,"cover_seconds":1.5,"registration_seconds":1,"category_seconds":3,"complete_seconds":5}'),
  ('0.1.0','codex','codex_items',1,'{"category":"equipment","content_id":"EQ-001","display_id":"E01","sort_order":1,"required_level":0,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"첫 장비를 받으세요."}'),
  ('0.1.0','codex','codex_items',2,'{"category":"equipment","content_id":"EQ-002","display_id":"E02","sort_order":2,"required_level":5,"start_gold":20,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +5단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',3,'{"category":"equipment","content_id":"EQ-003","display_id":"E03","sort_order":3,"required_level":10,"start_gold":20,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +10단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',4,'{"category":"equipment","content_id":"EQ-004","display_id":"E04","sort_order":4,"required_level":15,"start_gold":40,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +15단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',5,'{"category":"equipment","content_id":"EQ-005","display_id":"E05","sort_order":5,"required_level":20,"start_gold":40,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +20단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',6,'{"category":"equipment","content_id":"EQ-006","display_id":"E06","sort_order":6,"required_level":25,"start_gold":40,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +25단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',7,'{"category":"equipment","content_id":"EQ-007","display_id":"E07","sort_order":7,"required_level":30,"start_gold":60,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +30단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',8,'{"category":"equipment","content_id":"EQ-008","display_id":"E08","sort_order":8,"required_level":35,"start_gold":60,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +35단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',9,'{"category":"equipment","content_id":"EQ-009","display_id":"E09","sort_order":9,"required_level":40,"start_gold":60,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +40단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',10,'{"category":"equipment","content_id":"EQ-010","display_id":"E10","sort_order":10,"required_level":45,"start_gold":60,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +45단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',11,'{"category":"equipment","content_id":"EQ-011","display_id":"E11","sort_order":11,"required_level":50,"start_gold":80,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +50단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',12,'{"category":"equipment","content_id":"EQ-012","display_id":"E12","sort_order":12,"required_level":55,"start_gold":80,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +55단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',13,'{"category":"equipment","content_id":"EQ-013","display_id":"E13","sort_order":13,"required_level":60,"start_gold":80,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +60단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',14,'{"category":"equipment","content_id":"EQ-014","display_id":"E14","sort_order":14,"required_level":65,"start_gold":80,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +65단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',15,'{"category":"equipment","content_id":"EQ-015","display_id":"E15","sort_order":15,"required_level":70,"start_gold":80,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +70단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',16,'{"category":"equipment","content_id":"EQ-016","display_id":"E16","sort_order":16,"required_level":75,"start_gold":120,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +75단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',17,'{"category":"equipment","content_id":"EQ-017","display_id":"E17","sort_order":17,"required_level":80,"start_gold":120,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +80단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',18,'{"category":"equipment","content_id":"EQ-018","display_id":"E18","sort_order":18,"required_level":85,"start_gold":120,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +85단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',19,'{"category":"equipment","content_id":"EQ-019","display_id":"E19","sort_order":19,"required_level":90,"start_gold":120,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +90단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',20,'{"category":"equipment","content_id":"EQ-020","display_id":"E20","sort_order":20,"required_level":95,"start_gold":120,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +95단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',21,'{"category":"equipment","content_id":"EQ-021","display_id":"E21","sort_order":21,"required_level":100,"start_gold":300,"rare_weight":0,"legendary_weight":0,"hint":"직접 강화로 +100단계를 달성하세요."}'),
  ('0.1.0','codex','codex_items',22,'{"category":"relic","content_id":"R01","display_id":"R01","sort_order":22,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',23,'{"category":"relic","content_id":"R02","display_id":"R02","sort_order":23,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',24,'{"category":"relic","content_id":"R03","display_id":"R03","sort_order":24,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',25,'{"category":"relic","content_id":"R04","display_id":"R04","sort_order":25,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',26,'{"category":"relic","content_id":"R05","display_id":"R05","sort_order":26,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',27,'{"category":"relic","content_id":"R06","display_id":"R06","sort_order":27,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',28,'{"category":"relic","content_id":"R07","display_id":"R07","sort_order":28,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',29,'{"category":"relic","content_id":"R08","display_id":"R08","sort_order":29,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',30,'{"category":"relic","content_id":"R09","display_id":"R09","sort_order":30,"required_level":null,"start_gold":0,"rare_weight":2,"legendary_weight":1,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',31,'{"category":"relic","content_id":"R10","display_id":"R10","sort_order":31,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',32,'{"category":"relic","content_id":"R11","display_id":"R11","sort_order":32,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',33,'{"category":"relic","content_id":"R12","display_id":"R12","sort_order":33,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',34,'{"category":"relic","content_id":"R13","display_id":"R13","sort_order":34,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',35,'{"category":"relic","content_id":"R14","display_id":"R14","sort_order":35,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',36,'{"category":"relic","content_id":"R15","display_id":"R15","sort_order":36,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',37,'{"category":"relic","content_id":"R16","display_id":"R16","sort_order":37,"required_level":null,"start_gold":0,"rare_weight":3,"legendary_weight":2,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',38,'{"category":"relic","content_id":"R17","display_id":"R17","sort_order":38,"required_level":null,"start_gold":0,"rare_weight":4,"legendary_weight":5,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',39,'{"category":"relic","content_id":"R18","display_id":"R18","sort_order":39,"required_level":null,"start_gold":0,"rare_weight":4,"legendary_weight":5,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',40,'{"category":"relic","content_id":"R19","display_id":"R19","sort_order":40,"required_level":null,"start_gold":0,"rare_weight":4,"legendary_weight":5,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',41,'{"category":"relic","content_id":"R20","display_id":"R20","sort_order":41,"required_level":null,"start_gold":0,"rare_weight":4,"legendary_weight":5,"hint":"상점에서 유물을 구매하세요."}'),
  ('0.1.0','codex','codex_items',42,'{"category":"synergy","content_id":"S01","display_id":"S01","sort_order":42,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',43,'{"category":"synergy","content_id":"S02","display_id":"S02","sort_order":43,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',44,'{"category":"synergy","content_id":"S03","display_id":"S03","sort_order":44,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',45,'{"category":"synergy","content_id":"S04","display_id":"S04","sort_order":45,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',46,'{"category":"synergy","content_id":"S05","display_id":"S05","sort_order":46,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',47,'{"category":"synergy","content_id":"S06","display_id":"S06","sort_order":47,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"한 회차에 세 유물을 함께 장착하세요."}'),
  ('0.1.0','codex','codex_items',48,'{"category":"buff","content_id":"B01","display_id":"B01","sort_order":48,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',49,'{"category":"buff","content_id":"B02","display_id":"B02","sort_order":49,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',50,'{"category":"buff","content_id":"B03","display_id":"B03","sort_order":50,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',51,'{"category":"buff","content_id":"B04","display_id":"B04","sort_order":51,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',52,'{"category":"buff","content_id":"B05","display_id":"B05","sort_order":52,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',53,'{"category":"buff","content_id":"B06","display_id":"B06","sort_order":53,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',54,'{"category":"buff","content_id":"B07","display_id":"B07","sort_order":54,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}'),
  ('0.1.0','codex','codex_items',55,'{"category":"buff","content_id":"B08","display_id":"B08","sort_order":55,"required_level":null,"start_gold":0,"rare_weight":0,"legendary_weight":0,"hint":"파괴 보상으로 축복을 받으세요."}');

do $$
begin
  if not (with items as (
    select rule_data d from public.balance_rules where balance_version_id='0.1.0'
      and system_type='codex' and content_id='codex_items'
  ), definitions as (
    select system_type category,rule_data->>(system_type || '_id') id,rule_data source
    from public.balance_rules where balance_version_id='0.1.0' and (system_type,content_id) in
      (('equipment','equipment_definitions'),('relic','relics'),('synergy','synergies'),('buff','buff_definitions'))
  )
  select count(*)=55 and count(distinct id)=55 and sum((d->>'start_gold')::int)=1700
    and bool_and(case category
      when 'equipment' then d->'required_level'=source->'required_level'
      when 'relic' then (d->>'rare_weight',d->>'legendary_weight',source->>'grade')
        in (('2','1','common'),('3','2','rare'),('4','5','legendary'))
      else true end)
    from items join definitions on category=d->>'category' and id=d->>'content_id')
    then raise exception 'CODEX_CATALOG_MISMATCH'; end if;
end $$;
