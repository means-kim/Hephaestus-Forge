-- EQ-01~03: 장비 규칙과 저장 형식 검사
--
-- 장비 객체의 모양 (equipment_state는 객체 하나, inventory_state는 객체 배열)
--   instance_id uuid         장비 개체 ID. 진화·보관·교체 뒤에도 그대로다.
--   equipment_id text        장비 종류 EQ-001~021. 현재 단계의 외형과 같다.
--   initial_level, current_level, highest_level int
--   evolution_history int[]          처음 도달한 외형 인덱스
--   special_attempt_history int[]    처음 도전하거나 통과한 10단위 경계
--   protection_history text[]        발동한 보호 유물 ID. 표시용이라 같은 ID가 여러 번 들어갈 수 있다.
--   used_effects text[]              이 장비에 이미 쓴 효과 ID (예: "R19")
--   created_at, updated_at
--   slot_index 0~4, stored_order int 보관 장비에만 있다.
-- 활성 장비가 없는 동안(파괴·보관 직후 새 장비를 만들기 전)에는 equipment_state가 {}이다.

-- 외형 인덱스를 rule_level로 쓴다. display_scale과 base_emission은 아트 확정 전 임시값이다.
insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'equipment', 'equipment_definitions', d.i, jsonb_build_object(
    'equipment_id', 'EQ-' || lpad((d.i + 1)::text, 3, '0'), 'appearance_index', d.i, 'required_level', d.i * 5,
    'name', d.name, 'name_en', d.name_en, 'grade', d.grade, 'motif', d.motif, 'main_color', d.color, 'visual_feature', d.feature,
    'description', d.description, 'asset_key', 'equipment_' || lpad((d.i % 20 + 1)::text, 3, '0'), 'display_scale', 1.0,
    'base_emission', case d.grade when 'rare' then 0.3 when 'epic' then 0.5 when 'legendary' then 0.8 when 'mythic' then 1.2
      when 'transcendent' then 0.2 else 0 end, 'is_placeholder', true)
  from (values
    (0, '낡은 철검', null, 'common', '녹슨 한손검', '회갈색', '녹슨 검신과 낡은 가죽 손잡이', '이름 없는 대장장이가 처음으로 만들어 낸 검. 아직 그 어떤 전설도 품고 있지 않다.'),
    (1, '청동 단검', null, 'uncommon', '고대 청동 단검', '청동색', '넓고 짧은 삼각형 검신', '수없이 달구고 두드린 끝에 완성된 단검. 작은 검신에 장인의 정성이 담겨 있다.'),
    (2, '강철 장검', null, 'uncommon', '중세 장검', '은회색', '정교한 직선형 검신', '단단한 강철로 제작된 장검. 비로소 한 사람의 목숨을 맡길 수 있는 무기가 되었다.'),
    (3, '기사의 레이피어', null, 'rare', '서양 세검', '은색·청록색', '가느다란 검신과 화려한 가드', '달빛조차 꿰뚫을 듯 날카로운 검. 검신을 따라 희미한 마력이 흐르기 시작했다.'),
    (4, '월광의 시미터', null, 'rare', '중동 곡검', '청록색', '초승달 형태의 곡선 검신', '초승달의 모습을 본떠 만들어진 검. 어둠 속에서도 푸른 궤적을 남긴다.'),
    (5, '서리의 클레이모어', null, 'rare', '스코틀랜드 대검', '하늘색', '거대한 검신과 서리 결정', '대장간의 불꽃 속에서도 녹지 않는 검. 검날에 맺힌 서리는 결코 사라지지 않는다.'),
    (6, '흑요석 대검', null, 'epic', '창작', '검정·보라', '흑요석과 마력 균열', '용암 깊은 곳에서 탄생한 검. 검신의 균열 사이로 정체를 알 수 없는 힘이 새어 나온다.'),
    (7, '뇌명의 태도', null, 'epic', '동양 장검', '남색·보라', '긴 곡선 검신과 번개', '번개가 내리치는 순간을 검신에 가두었다. 검을 뽑을 때마다 천둥소리가 울려 퍼진다.'),
    (8, '월왕구천검', null, 'epic', '중국 역사', '청동·비취', '기하학적 문양과 고대 장식', '오랜 세월을 견뎌낸 고대 왕의 검. 검신에 새겨진 문양은 잊혀진 왕국의 위엄을 간직하고 있다.'),
    (9, '칠지도', null, 'epic', '백제 역사', '자수정·금색', '가지 형태로 뻗은 검신', '일곱 갈래의 검신에 각기 다른 신성한 힘이 깃들었다. 그 형상 자체가 하나의 의식이자 맹세이다.'),
    (10, '흐룬팅', 'Hrunting', 'legendary', '베오울프', '암금색', '고대 문양과 황금 검신', '수많은 전사들의 손을 거쳐 온 전설적인 검. 검신에는 오래된 영웅들의 기억이 남아 있다.'),
    (11, '주와이외즈', 'Joyeuse', 'legendary', '샤를마뉴 전승', '황금·적색', '왕관 형태의 가드와 보석', '왕의 권위와 영광을 상징하는 검. 황금빛 검신은 왕국의 번영을 노래한다.'),
    (12, '뒤랑달', 'Durandal', 'legendary', '롤랑의 노래', '금색·백색', '신성한 십자형 장검', '어떠한 시련에도 부러지지 않는 성검. 검의 주인이 쓰러진 뒤에도 그 맹세는 사라지지 않았다.'),
    (13, '칼라드볼그', 'Caladbolg', 'legendary', '아일랜드 전승', '금색·무지갯빛', '거대한 검신과 빛의 궤적', '한 번 휘두르면 하늘에 무지개가 걸리는 거대한 검. 그 궤적은 산맥마저 갈라놓는다.'),
    (14, '티르빙', 'Tyrfing', 'legendary', '북유럽 전승', '검정·황금', '저주받은 황금 문양과 검은 연기', '완벽한 기술과 끔찍한 저주가 공존하는 검. 검집에서 뽑힌 순간 반드시 대가를 요구한다.'),
    (15, '다인슬레이프', 'Dáinsleif', 'mythic', '북유럽 신화', '진홍·검정', '피처럼 흐르는 붉은 문양', '한 번 깨어난 저주는 결코 멈추지 않는다. 붉게 물든 검날은 끝없는 전투를 갈망한다.'),
    (16, '그람', 'Gram', 'mythic', '북유럽 전승', '적색·황금', '용의 비늘과 화염', '용을 쓰러뜨린 영웅의 검. 다시 벼려진 검신에는 용의 피와 불꽃이 흐르고 있다.'),
    (17, '쿠사나기노츠루기', 'Kusanagi-no-Tsurugi', 'mythic', '일본 신화', '청록·백금', '신성한 바람과 부유하는 검신', '거대한 뱀의 몸속에서 발견되었다고 전해지는 신검. 검날의 움직임에 따라 바람의 흐름마저 뒤바뀐다.'),
    (18, '찬드라하사', 'Chandrahasa', 'mythic', '인도 신화', '보라·은백색', '달빛을 머금은 초승달 형상', '신이 하사한 달빛의 검. 인간의 손으로는 만들어 낼 수 없는 완전한 아름다움을 지니고 있다.'),
    (19, '엑스칼리버', 'Excalibur', 'mythic', '아서왕 전설', '황금·백금', '거대한 광휘와 신성한 마법진', '선택받은 왕의 손에 쥐어지는 전설의 성검. 그 광휘 앞에서는 대장간의 불꽃조차 빛을 잃는다.'),
    (20, '초심', '初心', 'transcendent', '최초의 검으로 회귀', '회갈색·백금색', '낡은 철검과 동일한 외형 및 공간 왜곡', E'수없이 많은 검을 만들었다.\n\n왕의 검을 만들고, 영웅의 검을 만들고, 마침내 신의 검마저 만들어 냈다.\n\n모든 것을 뛰어넘은 순간, 모루 위에는 처음 만들었던 낡은 철검 한 자루가 놓여 있었다.\n\n그제야 대장장이는 자신이 처음 망치를 들었던 이유를 떠올렸다.')
  ) d (i, name, name_en, grade, motif, color, feature, description);

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_level, rule_data)
  select '0.1.0', 'equipment', 'equipment_grades', g.i, jsonb_build_object('grade', g.grade, 'display_name', g.name, 'sort_order', g.i,
    'min_level', g.min_level, 'max_level', g.max_level, 'color_hex', g.color, 'enable_aura', g.i >= 2, 'frame_asset_key', 'frame_' || g.grade)
  from (values (0, 'common', '일반', 0, 4, '#929292'), (1, 'uncommon', '고급', 5, 14, '#BC7845'), (2, 'rare', '희귀', 15, 29, '#34D5BF'),
    (3, 'epic', '영웅', 30, 49, '#AF66FF'), (4, 'legendary', '전설', 50, 74, '#FFC542'), (5, 'mythic', '신화', 75, 99, '#F03254'),
    (6, 'transcendent', '초월', 100, 100, '#FFF3C4')) g (i, grade, name, min_level, max_level, color);

insert into public.balance_rules (balance_version_id, system_type, content_id, rule_data) values ('0.1.0', 'equipment', 'equipment_config',
  '{"min_level": 0, "max_level": 100, "base_initial_level": 0, "max_initial_level": 10, "appearance_interval": 5,
    "glow_emission_gain": 0.4, "glow_scale_gain": 0.2, "new_equipment_duration": 0.25}');

-- 장비 객체 하나의 모양과 단계를 검사한다. 문제가 있으면 이유를, 없으면 null을 돌려준다.
create function public._equipment_object_error(p_equipment jsonb) returns text
language plpgsql immutable set search_path = '' as $$
declare
  v_key text;
  v_initial integer := (p_equipment ->> 'initial_level')::integer;
  v_current integer := (p_equipment ->> 'current_level')::integer;
  v_highest integer := (p_equipment ->> 'highest_level')::integer;
begin
  if (p_equipment ->> 'instance_id')::uuid is null then
    return 'INSTANCE_ID';
  end if;
  -- 최초 지급은 S05 계승 상한인 49까지다. 최고 단계는 최초·현재 단계보다 낮을 수 없다.
  if (v_initial between 0 and 49 and v_current between 0 and 100 and v_highest between greatest(v_initial, v_current) and 100) is not true then
    return 'LEVEL';
  end if;
  if p_equipment ->> 'equipment_id' is distinct from 'EQ-' || lpad((v_current / 5 + 1)::text, 3, '0') then
    return 'EQUIPMENT_ID';
  end if;
  foreach v_key in array array['evolution_history', 'special_attempt_history', 'protection_history', 'used_effects'] loop
    if jsonb_typeof(p_equipment -> v_key) is distinct from 'array' then
      return v_key;
    end if;
  end loop;
  return null;
end $$;

-- 현재 저장의 장비 전체를 검사한다. 거래 중간에는 활성 장비가 잠시 없을 수 있어 커밋 직전에 최종 상태만 본다.
-- 여기서 걸리면 서버 함수의 오류이므로 거래 전체를 취소한다.
create function public._equipment_check_save() returns trigger
language plpgsql security definer set search_path = '' as $$
declare
  v_save public.game_saves;
  v_active jsonb;
  v_error text;
begin
  select * into v_save from public.game_saves g where g.player_id = new.player_id;
  if not found then
    return null;
  end if;

  v_active := v_save.equipment_state;
  if v_active = '{}' then
    if exists (select 1 from public.game_runs r where r.run_id = v_save.run_id and r.status = 'in_progress') then
      v_error := 'NO_ACTIVE';
    end if;
  else
    v_error := public._equipment_object_error(v_active);
    if v_error is null and (v_active ->> 'current_level')::integer <> v_save.current_level then
      v_error := 'ACTIVE_LEVEL';
    end if;
    if v_error is null and v_active ? 'slot_index' then
      v_error := 'ACTIVE_SLOT';
    end if;
  end if;

  if v_error is null then
    select min(coalesce(public._equipment_object_error(e.item), case
        when ((e.item ->> 'slot_index')::integer between 0 and 4 and (e.item ->> 'stored_order')::integer >= 0) is not true then 'SLOT'
        when (e.item ->> 'current_level')::integer = 100 then 'STORED_100' end))
      into v_error from jsonb_array_elements(v_save.inventory_state) e (item);
  end if;
  if v_error is null then
    -- 활성과 보관을 합쳐 같은 ID가 없어야 하고 슬롯도 겹치지 않아야 한다.
    select case when count(*) <> count(distinct (e.item ->> 'instance_id')::uuid) then 'DUPLICATE_ID'
        when count(e.item ->> 'slot_index') <> count(distinct (e.item ->> 'slot_index')::integer) then 'DUPLICATE_SLOT' end
      into v_error
      from jsonb_array_elements(v_save.inventory_state || case when v_active = '{}' then '[]' else jsonb_build_array(v_active) end) e (item);
  end if;
  if v_error is not null then
    raise exception 'EQUIPMENT_STATE_INVALID: %', v_error;
  end if;
  return null;
end $$;

create constraint trigger check_equipment after insert or update of run_id, current_level, equipment_state, inventory_state
  on public.game_saves deferrable initially deferred for each row execute function public._equipment_check_save();

revoke all on function public._equipment_object_error(jsonb) from public, anon, authenticated;
revoke all on function public._equipment_check_save() from public, anon, authenticated;
