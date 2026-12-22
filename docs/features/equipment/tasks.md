# 장비 시스템 구현 작업

> [SYS-12 확정본](../data-save/spec-fixed.md) · [DB-01](../data-save/db-fixed.md) · [API-01](../data-save/api-fixed.md) · [LOG-01](../analytics/spec-fixed.md)
> 저장·통신·복구·시간 계산과 분석은 위 확정본을 우선한다. 기존 기능 확정본과 원문 QA에서 다른 기대값은 이 문서의 검증 기준으로 대체한다.

분석 검증은 참여·미선택·거절·철회 상태를 구분한다. 참여한 경우만 이벤트를 기록하고 미참여 시에도 게임 결과와 필수 기록이 같아야 한다.

[ADR-002](./adr.md) · [원본 기획서](./spec-original.md) · [확정 기획서](./spec-fixed.md) · [공통 기반과 재화](../currency/tasks.md#core)

한 장비는 강화·보관·교체를 거쳐도 같은 ID를 유지한다. 장비 기능이 위치와 기록을 쓰고 [보관함](../storage/tasks.md)이 이동 요청을 처리한다.

항목 아래의 ‘조건’은 그 항목을 체크하기 전에 함께 확인할 내용이다. 괄호 안은 합치기 전의 작업 번호이며, 다른 문서에서 그 번호를 가리키면 이 조건을 뜻한다.

## 기획 데이터와 인스턴스

- [x] EQ-01 `balance_rules`의 `equipment` 규칙으로 `equipment_definitions`에 EQ-001~021, `equipment_grades`에 7개 등급, `equipment_config`에 시작 단계·표시 계수를 등록한다. 0~100강 각 단계에 외형과 등급이 하나씩 대응하는지 확인한다.
  - 결과(2026-12-22): 밸런스 `0.1.0`에 21종·7등급·설정 1건을 등록했다. 외형 인덱스를 `rule_level`로 쓴다. 0~100강 101단계 모두 외형과 등급이 하나씩 대응하고, 외형의 등급이 구간의 등급과 같다. `display_scale`과 `base_emission`은 임시값이다. EQ-021은 EQ-001과 같은 `asset_key`를 쓴다.
- [x] EQ-02 `equipment_state`와 `inventory_state`에 장비 UUID, 종류, 최초·현재·최고 단계, 진화·도전·보호·장비별 발동 이력을 넣는다. `game_saves.current_level`과 활성 단계를 대조한다.
  - 약속: `game_saves`에 `highest_level >= current_level` 제약이 있다. `current_level`을 올릴 때는 같은 `update`에서 `highest_level = greatest(highest_level, 새 단계)`도 쓴다.
  - 결과(2026-12-22): 장비 객체의 모양을 `20261222120000_equipment_data.sql` 머리말에 적었다. 활성 장비의 단계가 `game_saves.current_level`과 다르면 저장을 거절한다.
  - 약속: `used_effects`는 효과 ID 문자열 배열이다(예: `["R19"]`). 활성·보관 장비의 모양이 같고, 보관 장비에만 `slot_index`와 `stored_order`가 더 있다.
- [x] EQ-03 진행 중 활성 1개, 보관 최대 5개, 슬롯 0~4와 전체 UUID 유일성을 거래 완료 전에 검사한다. 교환 성공 뒤 이력을 대조하고 중복 장비·잘못된 슬롯은 전체 원복한다.
  - 결과(2026-12-22): `game_saves`의 지연 제약 트리거가 커밋 직전에 최종 상태를 검사한다. 거래 중간에 활성 장비가 잠시 없어도 된다. 잘못된 상태 17종과 보관 6개가 거절됨을 확인했다. 활성·보관 교환 뒤 여섯 장비의 ID와 이력이 같았다. 종료된 회차는 활성 장비가 없어도 된다. 교환은 시험 SQL로 직접 바꿔 확인했고 `_equipment_move`는 EQ-07에서 만든다. 시험 데이터는 롤백했다.

## 장비 내부 함수

- [ ] EQ-04 `_equipment_initial_level`에서 일반 지급 단계를 0~10으로 제한한다. 현재 도감·유물 보너스는 0으로 검증하고 [유물](../relic/tasks.md) 집계 함수 준비 후 `equipment_create`의 `initial_level_bonus`를 연결한다.
  - 조건(EQ-19): 도감은 시작 강화 단계를 올리지 않아 `L_dex = 0`이다.
- [ ] EQ-05 `_equipment_create`에서 활성 장비 중복을 거절한다. 일반 지급 또는 S05 계승 단계로 세 단계 값을 초기화하고 시작 외형만 기록한다. `_equipment_init_run`은 새 회차에만 이전 장비를 정리하고 첫 장비를 만든다.
- [ ] EQ-06 `_equipment_apply_enhance`에 단계 갱신과 이력 추가를 구현한다. 건너뛴 외형과 10단위 경계를 모두 반환하고 처음 도달한 이력은 중복 저장하지 않는다. 장비 보호 이력은 표시용으로 남기고 R19 사용 제한 판정은 유물 기능에 맡긴다.
  - 조건(EQ-13): 4→5, 14→15, 74→75, 99→100 경계에서 외형 인덱스와 등급을 확인한다. 여러 구간을 건너뛴 뒤 하락·재상승해도 최초 도달 이력과 최고 단계가 보존돼야 한다.
- [ ] EQ-07 `_equipment_move`는 위치만 바꾼다. `_equipment_snapshot`은 `state_changes.active_equipment`와 `state_changes.storage`에 들어갈 동일한 형식으로 장비와 빈 슬롯 위치를 반환한다.
  - 조건(EQ-14): 활성 1개와 보관 5개 상태에서 교환은 성공하고 중복 활성·잘못된 슬롯·타인 장비 변경은 실패하는지 확인한다. 실패 전후 ID와 이력을 비교한다.
- [ ] EQ-08 `_equipment_is_profitable`로 `initial_level < current_level < 100`을 판정한다. `_equipment_delete`는 대상 전체의 소유·존재 여부를 확인하고 진행 중 100강 삭제를 거부한다.
  - 조건(EQ-15): 최초 지급 단계와 같은 장비는 무상 판매, 1단계 상승 후 정상 판매인지 검사한다.

## 클라이언트와 외형

- [ ] EQ-09 기획 DTO 3종과 `EquipmentInstanceDto`, `EquipmentSnapshotDto`를 만든다. `EquipmentManager`가 다른 행동 응답과 회차 복원 결과를 받아 장비를 교체한다. 전용 공개 RPC는 만들지 않는다.
- [ ] EQ-10 `EquipmentAppearanceResolver`와 `EquipmentGlowCalculator`로 단계별 외형·등급과 구간 내 발광량을 계산한다. `EquipmentEvolutionDiff`로 최초 진화와 재도달을 구분한다.
- [ ] EQ-11 활성·보관 표시 UseCase를 `EquipmentView`와 `EquipmentNameplateView`에 연결한다. `EquipmentVisualCatalog`에 스프라이트·등급 테두리·오라·파티클 참조를 매핑한다.
- [ ] EQ-12 신규 지급, 5강 진화, 하락 복귀, EQ-021 초심의 7초 최종 진화를 분리한다. [강화](../enhance/tasks.md) 결과의 첫 도달 목록을 사용하고 최종 연출이 끝나면 결과 화면으로 넘긴다.

## 완료 확인

- [ ] EQ-16 원본 §17·§18(EQ-EX-01~25, EQ-TC-01~50)에서 구현 범위에 해당하는 사례를 실행하고 결과를 기록한다. 원본과 다른 기대값은 확정 기획서와 ADR §2.8~2.9를 따른다.
  - 조건(EQ-14): 보관·교체 성공 시 B04·B07만 종료하고 슬롯 이동·실패 시 효과를 유지한다. +99 재장착 시 입력 정지를 확인한다.
  - 조건(EQ-15): S05의 +49 지급과 일반 지급 상한 +10을 구분하고 일반 대성공으로 +100이 되지 않음을 확인한다. +80 파괴와 S05로 +40 장비를 받아 세 단계가 40으로 시작하는지, +41부터 정상 판매·보관이 가능한지 검사한다. 타이틀 복귀와 재실행 뒤에도 +40과 귀속 SB04를 보존하고 첫 유효 강화에 한 번 적용한다.
  - 조건(EQ-17): [공통 기반](../currency/tasks.md#core)과 연결해 권한·재접속을 검사한다. Unity 컴파일과 [lint](../../../CLAUDE.md)를 통과하고 변경한 에셋과 `.meta` 파일을 대조한다.

## 후속 기획

도감 해금은 [도감 작업표](../codex/tasks.md)에서 수행하며 도감 시작 단계 보너스는 제공하지 않는다. 시작 단계에 따른 반복 판매 수익과 최종 아트·발광 계수는 각각 경제·아트 검증 후 확정한다.

## 다른 작업표에서 맡는 항목

내용이 겹쳐 한 곳으로 합쳤다. 아래 번호의 내용은 오른쪽 항목의 조건에 있다.

- EQ-18 → [CDX-04](../codex/tasks.md)
- EQ-19 → [CDX-04](../codex/tasks.md)
- EQ-20 → [ANA-08](../analytics/tasks.md)
