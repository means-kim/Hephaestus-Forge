# 장비 시스템 구현 작업

[ADR-002](./adr.md) · [원본 기획서](./spec-original.md) · [확정 기획서](./spec-fixed.md) · [공통 기반과 재화](../currency/tasks.md#core)

한 장비는 강화·보관·교체를 거쳐도 같은 ID를 유지한다. 장비 기능이 위치와 기록을 쓰고 [보관함](../storage/tasks.md)이 이동 요청을 처리한다.

## 기획 데이터와 인스턴스

- [ ] EQ-01 `equipment_definitions`에 EQ-001~021, `equipment_grades`에 7개 등급, `equipment_config`에 시작 단계·표시 계수를 등록한다. 0~100강 각 단계에 외형과 등급이 하나씩 대응하는지 확인한다.
- [ ] EQ-02 `equipment_instances`에 ID, 소유자, 최초·현재·최고 단계, 위치와 슬롯, 진화·특수 도전·보호 이력을 정의한다. 단계 범위와 최고 단계 제약을 추가한다.
- [ ] EQ-03 활성은 `active, 0`, 보관은 `storage, 0~4`로 제한한다. `(user_id, location, slot_index)`에 지연 유일 제약을 걸어 교환 중 임시 중복은 허용하고 커밋 시 중복을 거절한다.

## 장비 내부 함수

- [ ] EQ-04 `_equipment_initial_level`에서 일반 지급 단계를 0~10으로 제한한다. 현재 도감·유물 보너스는 0으로 검증하고 [유물](../relic/tasks.md) 집계 함수 준비 후 `equipment_create`의 `initial_level_bonus`를 연결한다.
- [ ] EQ-05 `_equipment_create`에서 활성 장비 중복을 거절한다. 일반 지급 또는 S05 계승 단계로 세 단계 값을 초기화하고 시작 외형만 기록한다. `_equipment_init_run`은 새 회차에만 이전 장비를 정리하고 첫 장비를 만든다.
- [ ] EQ-06 `_equipment_apply_enhance`에 단계 갱신과 이력 추가를 구현한다. 건너뛴 외형과 10단위 경계를 모두 반환하고 처음 도달한 이력은 중복 저장하지 않는다. 장비 보호 이력은 표시용으로 남기고 R19 사용 제한 판정은 유물 기능에 맡긴다.
- [ ] EQ-07 `_equipment_move`는 위치만 바꾼다. `_equipment_snapshot`은 `state.active_equipment`와 `state.storage`에 들어갈 동일한 형식으로 장비와 빈 슬롯 위치를 반환한다.
- [ ] EQ-08 `_equipment_is_profitable`로 `initial_level < current_level < 100`을 판정한다. `_equipment_delete`는 대상 전체의 소유·존재 여부를 확인하고 진행 중 100강 삭제를 거부한다.

## 클라이언트와 외형

- [ ] EQ-09 기획 DTO 3종과 `EquipmentInstanceDto`, `EquipmentSnapshotDto`를 만든다. `EquipmentManager`가 다른 행동 응답과 회차 복원 결과를 받아 장비를 교체한다. 전용 공개 RPC는 만들지 않는다.
- [ ] EQ-10 `EquipmentAppearanceResolver`와 `EquipmentGlowCalculator`로 단계별 외형·등급과 구간 내 발광량을 계산한다. `EquipmentEvolutionDiff`로 최초 진화와 재도달을 구분한다.
- [ ] EQ-11 활성·보관 표시 UseCase를 `EquipmentView`와 `EquipmentNameplateView`에 연결한다. `EquipmentVisualCatalog`에 스프라이트·등급 테두리·오라·파티클 참조를 매핑한다.
- [ ] EQ-12 신규 지급, 5강 진화, 하락 복귀, EQ-021 초심의 7초 최종 진화를 분리한다. [강화](../enhance/tasks.md) 결과의 첫 도달 목록을 사용하고 최종 연출이 끝나면 결과 화면으로 넘긴다.

## 검증

- [ ] EQ-13 4→5, 14→15, 74→75, 99→100 경계에서 외형 인덱스와 등급을 확인한다. 여러 구간을 건너뛴 뒤 하락·재상승해도 최초 도달 이력과 최고 단계가 보존돼야 한다.
- [ ] EQ-14 활성 1개와 보관 5개 상태에서 교환은 성공하고 중복 활성·잘못된 슬롯·타인 장비 변경은 실패하는지 확인한다. 실패 전후 ID와 이력을 비교한다. 보관·교체 성공 시 B04·B07만 종료하고 슬롯 이동·실패 시 효과를 유지한다. +99 재장착 시 입력 정지를 확인한다.
- [ ] EQ-15 최초 지급 단계와 같은 장비는 무상 판매, 1단계 상승 후 정상 판매인지 검사한다. S05의 +49 지급과 일반 지급 상한 +10을 구분하고 일반 대성공으로 +100이 되지 않음을 확인한다. +80 파괴와 S05로 +40 장비를 받아 세 단계가 40으로 시작하는지, +41부터 정상 판매·보관이 가능한지 검사한다. 재접속 시 계승 단계는 유지하고 SB04는 지운다.

## 완료 확인

- [ ] EQ-16 원본 §17·§18(EQ-EX-01~25, EQ-TC-01~50)에서 구현 범위에 해당하는 사례를 실행하고 결과를 기록한다. 원본과 다른 기대값은 확정 기획서와 ADR §2.8~2.9를 따른다.
- [ ] EQ-17 [공통 기반](../currency/tasks.md#core)과 연결해 권한·재접속을 검사한다. Unity 컴파일과 [lint](../../../CLAUDE.md)를 통과하고 변경한 에셋과 `.meta` 파일을 대조한다.

## 후속 기획

도감 해금과 시작 단계 보너스는 보류한다. 시작 단계에 따른 반복 판매 수익과 최종 아트·발광 계수는 각각 경제·아트 검증 후 확정한다.
