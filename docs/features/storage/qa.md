# STO-17 원문 QA 대응표

[원문](./spec-original.md) · [확정 기준](./spec-fixed.md) · [작업표](./tasks.md) · [롤백 시험](./verify.sql) · [실서버 검증](../../qa/server-check.md)

원문 순서로 번호를 붙였다. 판정은 적힌 범위에만 적용한다. 여러 판정이 있으면 뒤의 검사가 남아 있다.

- **통과**는 이전 실행 근거가 있다. E는 PR #36 시점의 EditMode 결과(257/257), Q는 작업표에 기록된 verify.sql 롤백 결과의 검사명, S는 server-check.md §3의 실제 서버 결과다. 신규 코드는 이 기록에 포함되지 않는다.
- **작성**은 이번에 추가하거나 변경한 EditMode 검사다. 실행하지 않았다. **부분**은 기존 검사가 일부 조건만 다룬다.
- **미검**은 직접 대응하는 자동 검사를 찾지 못했다. **서버**는 실제 거래·저장 판정, **화면**은 씬·입력·연출 확인이 필요하다. 모의 응답으로 서버 판정을 입증할 수 없다.

Q는 [PR #23](https://github.com/means-kim/Hephaestus-Forge/pull/23)의 STORAGE_OK, 강화 Q는 [강화 시험](../enhance/verify.sql)과 [ENHANCE_OK 기록](../enhance/tasks.md)이다. 장비 이동은 내부 SQL과 요청 의도까지만 대응한다. 서버 공개 API와 회생 판정은 공용 담당의 연결이 필요하다.

## 20.1. 기본 보관

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 1 | 최초 지급 단계와 동일한 장비를 보관할 수 없는가? | 통과 E Eligibility · Q BAD_ELIGIBILITY |
| 2 | 최초 지급 단계보다 낮은 장비를 보관할 수 없는가? | 통과 E Eligibility · Q BAD_ELIGIBILITY |
| 3 | 최초 지급 단계보다 높은 장비를 보관할 수 있는가? | 통과 E Eligibility · Q STORE |
| 4 | 장비 보관 후 신규 장비가 정상적으로 지급되는가? | 통과 Q STORE · 활성 ID 교체 |
| 5 | 보관 시 재화가 차감되지 않는가? | 작성 StoreDoesNotApplySaleOrConsumeCurrency · 서버 보관 전후 재화 전량 대조 필요 |
| 6 | 최대 보관 수량이 5개로 제한되는가? | 통과 E ReadsStorageRuleFromMigration·InvalidSnapshotsAreRejected · Q FULL |
| 7 | 동일한 장비를 여러 개 보관할 수 있는가? | 작성 SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · 서버 동종 ID별 보관 |
| 8 | 장비 보관 후 콤보가 초기화되는가? | 통과 S 보관·교체 · 강화 Q STORE |
| 9 | 보관 후 장비 귀속 일시 버프가 제거되는가? | 통과 Q STORE·SWAP99 · E OnlyLeavingBoundEffectsAreShown |

## 20.2. 자동 보관

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 10 | 목표 강화 단계에 정확히 도달하면 자동 보관되는가? | 통과 강화 Q STORE · 작성 TargetCrossingAppliesEquipmentAndShopAfterStrike |
| 11 | 대성공으로 목표 단계를 초과해도 자동 보관되는가? | 작성 TargetCrossingAppliesEquipmentAndShopAfterStrike +14→+17 · 서버 초과 판정 |
| 12 | 가장 앞에 있는 빈 슬롯으로 보관되는가? | 통과 S 자동 보관 · E StoreButton |
| 13 | 빈 슬롯이 없으면 활성 장비가 자동 판매되는가? | 통과 강화 Q AUTO_SELL·AUTO_SHOP · S 자동 판매 |
| 14 | 99강에 도달하면 자동 보관되지 않는가? | 통과 강화 Q PAUSE · E ReachingAndReequippingFinalItemRequiresFinalInputEachTime |
| 15 | 99강에 도달하면 자동 판매되지 않는가? | 통과 강화 Q PAUSE·PAUSED_REJECT |
| 16 | 100강에 도달하면 엔딩이 우선하는가? | 통과 E FinalSendsPlayTimeAndLeavesRunOnlyAfterClear · 화면 엔딩 전환 |
| 17 | 목표 단계 이상에서 추가 강화 시 중복 자동 보관이 발생하지 않는가? | 작성 AboveTargetResponseDoesNotStoreAgain · 서버 재발동 검사 |

## 20.3. 장비 교체

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 18 | 활성 장비와 보관 장비가 정상적으로 교체되는가? | 통과 Q SWAP99 · S 보관·교체 |
| 19 | 최초 지급 단계 이하 장비의 교체가 차단되는가? | 통과 E Eligibility · 화면 교체 안내 |
| 20 | 교체 확인 팝업이 출력되는가? | 부분 E SwapStopsWhenConfirmationIsNoLongerValid · 화면 팝업 |
| 21 | 교체 취소 시 모든 상태가 유지되는가? | 통과 E SwapStopsWhenConfirmationIsNoLongerValid 취소 |
| 22 | 장비 고유 ID가 유지되는가? | 통과 Q SWAP99 · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory |
| 23 | 장비별 최고 강화 기록이 유지되는가? | 통과 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · 서버 재조회 |
| 24 | 장비별 보호 사용 이력이 유지되는가? | 통과 Q SWAP99 R19 · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory |
| 25 | 교체 후 신규 장비가 추가 지급되지 않는가? | 통과 Q SWAP99 양쪽 ID · 서버 전체 지급 수 검산 별도 |
| 26 | 교체 후 콤보가 초기화되는가? | 통과 Q SWAP99 · S 교체 |
| 27 | 장착 유물이 유지되는가? | 미검 서버 · 교체 전후 장착 유물과 효과별 상태 비교 |

## 20.4. 판매

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 28 | 보관 장비를 개별 판매할 수 있는가? | 부분 Q SALE 판매 후 보관 · 서버 단독 판매 |
| 29 | 선택 장비를 일괄 판매할 수 있는가? | 통과 S 일괄 판매 · 화면 선택 전달 |
| 30 | 전체 선택 버튼이 정상적으로 동작하는가? | 작성 SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · 화면 전체 선택 버튼 |
| 31 | 빈 슬롯이 전체 선택에서 제외되는가? | 통과 E RestoresGapsAndExcludesFinalChallengeFromBatch · 작성 SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment |
| 32 | 99강 장비가 전체 선택에서 제외되는가? | 통과 E RestoresGapsAndExcludesFinalChallengeFromBatch · SellTests 일괄 판매 |
| 33 | 고등급 장비 판매 확인이 정상적으로 작동하는가? | 통과 E SellTests 단계와 사라질 효과 · 작성 CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment · 화면 특별 경고 |
| 34 | 보관 장비 판매 후 활성 장비가 유지되는가? | 미검 서버 · 단독 판매 후 활성 ID 대조 |
| 35 | 보관 장비 판매 후 강화 콤보가 유지되는가? | 미검 서버 · 단독 판매 전후 콤보 유지 |
| 36 | 판매 후 보관이 중복 지급 없이 처리되는가? | 부분 Q SALE·ROLLBACK · S 판매 후 보관 · 작성 SaleBeforeStoreNotifiesShopOnlyAfterPaymentAndReplacement · 서버 동일 요청 재시도 미검 |
| 37 | 판매 취소 시 보관이 진행되지 않는가? | 작성 CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment |

## 20.5. 드래그 앤 드롭

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 38 | 활성 장비를 빈 슬롯으로 이동할 수 있는가? | 통과 E Drop · 화면 포인터 |
| 39 | 사용 중인 슬롯으로 이동 시 교체 확인이 출력되는가? | 통과 E Drop · 화면 교체창 |
| 40 | 보관 장비를 모루로 이동할 수 있는가? | 통과 E Drop · 화면 모루 |
| 41 | 보관함 내부 장비 위치를 교환할 수 있는가? | 부분 Q MOVE · E Drop · 작성 MoveRequiresLoadedSlotsAndDoesNotChangeLocalOrder · 공개 요청 연결 필요 |
| 42 | 잘못된 위치에 놓으면 원래 위치로 복귀하는가? | 통과 E Drop 판정 · 작성 RestoreCancelsDragWithoutWaitingForPointerUp · 화면 복귀 |
| 43 | 드래그 중 강화가 발생하지 않는가? | 작성 RestoreCancelsDragWithoutWaitingForPointerUp · 화면 실제 강화 입력 |
| 44 | 드래그 취소 시 장비가 복제되거나 사라지지 않는가? | 작성 RestoreCancelsDragWithoutWaitingForPointerUp · 화면 포인터 취소 |

## 20.6. 게임필 및 입력

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 45 | 보관 연출이 0.2초 동안 재생되는가? | 부분 E ReadsStorageRuleFromMigration 0.2초 · 화면 실측 |
| 46 | 교체 연출이 0.3초 동안 재생되는가? | 부분 E ReadsStorageRuleFromMigration 0.3초 · 화면 실측 |
| 47 | 장비 이동 및 축소 애니메이션이 정상적으로 표시되는가? | 미검 화면 · 이동 경로와 축소 |
| 48 | 등급별 파티클 색상이 올바른가? | 미검 화면 · 등급 색상 |
| 49 | 모루 충돌 시 불꽃과 효과음이 출력되는가? | 미검 화면 · 모루 불꽃과 음향 |
| 50 | 슬롯 반동 및 발광이 정상적으로 표시되는가? | 미검 화면 · 반동과 발광 |
| 51 | 연출 중 모든 게임플레이 입력이 차단되는가? | 부분 E ReachingAndReequippingFinalItemRequiresFinalInputEachTime · 화면 전체 입력 |
| 52 | 연출 종료 후 정상적으로 입력할 수 있는가? | 부분 E ReachingAndReequippingFinalItemRequiresFinalInputEachTime · 화면 종료 후 조작 |

## 20.7. 데이터 및 예외 처리

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 53 | 게임 재실행 후 장비 위치가 유지되는가? | 부분 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · 서버 새 실행 후 위치 |
| 54 | 게임 재실행 후 장비 강화 단계가 유지되는가? | 부분 E ResumeFinalThenSyncLowerItemWithoutLosingTheStoredHistory · 서버 재로그인 |
| 55 | 연출 중 강제 종료 시 데이터가 정상적으로 복구되는가? | 부분 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · 서버 강제 종료 복구 |
| 56 | 장비 복제 현상이 발생하지 않는가? | 통과 E InvalidSnapshotsAreRejected · S 순서 2 보관 동시 요청 · 서버 종료 경계 추가 |
| 57 | 장비 유실 현상이 발생하지 않는가? | 부분 Q ROLLBACK · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · 서버 재시작 |
| 58 | 재화 부족 상태에서도 보관 장비 판매가 가능한가? | 미검 서버 · 보유 재화 0에서 보관품 단독 판매 |
| 59 | 진행 가능한 행동이 존재하면 게임 오버가 발생하지 않는가? | 미검 서버 · 회생 경로 존재 시 게임 오버 보류 |

## §18 예외 처리

아래 번호는 위 사례의 판정과 근거를 가리킨다.

| 원문 상황과 처리 | 대응 사례 또는 별도 검사 |
| --- | --- |
| 최초 지급 단계 이하 장비 보관 → 차단 및 안내 | 1·2 · 화면 안내 |
| 최초 지급 단계 이하 장비 교체 → 차단 및 안내 | 19 |
| 빈 슬롯 교체 요청 → 보관 입력 규칙 적용 또는 무시 | 통과 E Drop·RestoresGapsAndExcludesFinalChallengeFromBatch |
| 가득 찬 상태에서 수동 보관 → 교체 또는 판매 선택 | 통과 E StoreButton · 화면 선택 |
| 가득 찬 상태에서 자동 보관 → 활성 장비 자동 판매 | 13 |
| 99강 자동 보관 → 차단 | 14 |
| 99강 자동 판매 → 차단 | 15 |
| 99강 개별 판매 → 특별 확인 팝업 | 33 |
| 99강 일괄 판매 → 선택 제외 | 32 |
| 100강 보관 → 엔딩 우선 | 16 |
| 동일 슬롯으로 드래그 → 원래 위치 복귀 | 42 |
| 유효하지 않은 위치에 드롭 → 원래 위치 복귀 | 42 |
| 장비 이동 중 중복 입력 → 입력 무시 | 43 · E SwapStopsWhenConfirmationIsNoLongerValid |
| 강화 연출 중 보관 → 입력 무시 | 부분 E TargetCrossingAppliesEquipmentAndShopAfterStrike |
| 판매 처리 중 교체 → 입력 무시 | 작성 CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment |
| 교체 확인 팝업 취소 → 기존 상태 유지 | 21 |
| 판매 확인 팝업 취소 → 기존 상태 유지 | 37 |
| 존재하지 않는 슬롯 접근 → 요청 무시 | 통과 E Drop · 작성 MoveRequiresLoadedSlotsAndDoesNotChangeLocalOrder |
| 처리 대상 장비가 변경됨 → 요청 취소 및 UI 갱신 | 통과 E SwapStopsWhenConfirmationIsNoLongerValid · Q TARGET_CHANGED · 화면 갱신 |
| 보관 장비 전부 판매 → 빈 슬롯 유지 | 작성 SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · 서버 판매 후 위치 |
| 장비 이동 연출 중 강제 종료 → 확정 데이터 복구 | 55 |
| 재화 부족 → 실제 진행 가능 행동 확인 | 58·59 |
