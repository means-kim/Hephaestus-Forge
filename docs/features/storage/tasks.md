# 보관함 시스템 구현 작업

[ADR-005](./adr.md) · [원본 기획서](./spec-original.md)

[장비](../equipment/tasks.md)의 위치 함수와 [강화 선행 작업](../enhance/tasks.md#enhance-base)을 사용한다. 판매 후 보관은 [판매](../sell/tasks.md)의 내부 함수를 같은 트랜잭션에서 호출한다.

## 서버와 슬롯 규칙

- [ ] STO-01 `storage_config`에 슬롯 수 5와 연출·드래그 수치를 넣는다. 장비의 위치 컬럼만 사용하고 보관 장비를 별도 복제하지 않는다.
- [ ] STO-02 `_storage_first_empty_slot`에서 0~4 중 가장 작은 빈 인덱스 또는 null을 반환한다. 중간 장비를 팔아도 뒤 슬롯을 당기지 않는다.
- [ ] STO-03 `_storage_store_active`에서 보관 가능 여부와 빈 슬롯을 검증한 뒤 위치 변경 → 신규 장비 지급 → 콤보·입력 정지 해제를 처리한다. 수동·자동 보관이 같은 함수를 쓴다.
- [ ] STO-04 `store_equipment`에 수동 보관과 판매 후 보관을 구현한다. 채워진 슬롯은 확인한 장비 ID와 일치할 때만 `_sell_core`의 `stored` 판매를 실행한다. 이후 보관 실패 시 판매·재화·상점까지 되돌린다.
- [ ] STO-05 `swap_equipment`에서 두 행을 잠그고 교체 대상 ID와 활성 장비의 보관 자격을 재검증한다. `_equipment_move`를 두 번 호출하고 새 장비 지급 없이 콤보와 입력 정지를 해제한다.
- [ ] STO-06 `move_storage_slot`은 빈 슬롯 이동과 점유 슬롯 교환을 처리한다. 동일 슬롯·잘못된 인덱스·빈 출발지는 변경 없이 거절하고 활성 장비와 콤보를 유지한다.

## 입력과 화면

- [ ] STO-07 `StorageConfigDto`, 응답·결과 DTO와 `StorageRepository`, `StorageManager`를 만든다. `StorageSlots`와 `StorageViewModel`은 서버의 빈칸을 보존하고 선택·드래그는 화면에만 유지한다.
- [ ] STO-08 `ResolveStorageInputUseCase`와 `StoreButtonPolicy`로 빈칸이 0개면 관리 화면, 1개면 즉시 보관, 2개 이상이면 슬롯 선택으로 분기한다.
- [ ] STO-09 슬롯 바와 Tab 상세 팝업을 연결한다. 숫자키 1~5는 서버 슬롯 0~4로 변환하고 빈 슬롯은 보관, 점유 슬롯은 교체 확인, 자격 미달은 안내로 처리한다.
- [ ] STO-10 `StorageDragController`와 `DragDropResolver`에 원본 §9.1의 출발·도착 조합을 적용한다. 유효하지 않은 드롭은 원위치로 복귀하고 RPC를 보내지 않는다.
- [ ] STO-11 `StoreEquipmentUseCase`, `SwapEquipmentUseCase`, `MoveStorageSlotUseCase`를 연결한다. 교체 전 확인 팝업을 띄우고 보관 0.2초·교체 0.3초 연출 및 응답 대기 중 중복 입력을 막는다.
- [ ] STO-12 `StorageFullPopup`에 교체·판매 후 보관·취소를 구성한다. `SellAndStoreUseCase`는 판매 확인 등급을 조회한 뒤 `store_equipment` 한 번만 호출한다.
- [ ] STO-13 개별·일괄 판매는 판매 UseCase를 재사용한다. 전체 선택에서 빈 슬롯과 99강을 제외하고 개별 99강 판매는 특별 경고를 거친다.

## 검증

- [ ] STO-14 최초 지급 단계 이하의 장비와 계승 직후 장비는 보관·교체할 수 없어야 한다. 수동 99강 보관·교체는 가능하고 100강은 거부되는지 확인한다.
- [ ] STO-15 교체 확인 중 대상 변경, 공간 부족, 판매 후 지급 실패를 재현한다. 실패 전후 장비 ID·위치·재화·상점이 같고 동일 ID 재시도 시 결과가 중복되지 않아야 한다.
- [ ] STO-16 목표 통과 시 첫 빈 슬롯 사용, 만석 시 99강 미만 자동 판매, 99강 도달 시 입력 정지를 각각 검증한다. 재접속 뒤 위치와 기록은 유지되고 임시 선택은 사라져야 한다.

## 완료 확인

- [ ] STO-17 원본 §18·§20(보관·교체·이동·판매와 복원)에서 구현 범위에 해당하는 사례를 실행하고 결과를 기록한다. 원본과 다른 기대값은 ADR §2.8~2.9를 따른다.
- [ ] STO-18 [공통 기반](../currency/tasks.md#core)과 연결해 권한·재접속을 검사한다. Unity 컴파일과 [lint](../../../CLAUDE.md)를 통과하고 변경한 에셋과 `.meta` 파일을 대조한다.

## 후속 기획

장비 귀속 버프와 게임 오버 판정, 도감 연동은 보류한다. 팝업 취소 키와 드래그 감도·복귀 시간은 UI 검증 후 조정한다.
