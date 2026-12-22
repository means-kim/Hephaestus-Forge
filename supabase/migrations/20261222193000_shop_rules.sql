-- SHP-01. 구간 시작 단계를 rule_level로 사용한다. 재추첨 상한은 플레이 테스트 전 임시값이다.
insert into public.balance_rules(balance_version_id,system_type,content_id,rule_level,rule_data) values
  ('0.1.0','shop','shop_config',0,'{"id":1,"slot_count":3,"max_locked_count":1,"refresh_cost":1,"guarantee_common_at_start":true,"guarantee_common_on_first_ether":true,"max_reroll_attempts":20,"is_placeholder":true,"refresh_duration":0.3,"legendary_refresh_duration":0.7,"triple_legendary_duration":1.0}'),
  ('0.1.0','shop','shop_probability_table',0,'{"min_level":0,"max_level":14,"common_weight":70,"rare_weight":25,"legendary_weight":5}'),
  ('0.1.0','shop','shop_probability_table',15,'{"min_level":15,"max_level":29,"common_weight":65,"rare_weight":28,"legendary_weight":7}'),
  ('0.1.0','shop','shop_probability_table',30,'{"min_level":30,"max_level":49,"common_weight":55,"rare_weight":35,"legendary_weight":10}'),
  ('0.1.0','shop','shop_probability_table',50,'{"min_level":50,"max_level":74,"common_weight":45,"rare_weight":40,"legendary_weight":15}'),
  ('0.1.0','shop','shop_probability_table',75,'{"min_level":75,"max_level":98,"common_weight":35,"rare_weight":40,"legendary_weight":25}'),
  ('0.1.0','shop','shop_probability_table',99,'{"min_level":99,"max_level":99,"common_weight":30,"rare_weight":40,"legendary_weight":30}');
