# STO-17 원문 QA 대응표

[원문](./spec-original.md) · [확정 기준](./spec-fixed.md) · [작업표](./tasks.md) · [롤백 시험](./verify.sql) · [실서버 검증](../../qa/server-check.md)

원문 순서로 번호를 붙였다. 2026-12-24에 통합 브랜치 `400b3197`의 코드와 아래 근거로 판정을 갱신했다. 판정은 적힌 범위에만 적용한다. "화면"이 적힌 사례는 통과라도 그 조작의 재생 확인이 남아 있다.

- **통과**는 규칙이나 처리를 확인한 근거가 있다. **부분**은 일부 조건만 확인했다. **미검**은 직접 대응하는 근거가 없다.
- **E**는 통합 EditMode `ce7e4cc6` 결과(1924/1924 통과)의 시험 이름이다. 모의 응답을 쓰므로 서버 판정을 입증하지 않는다.
- **C**는 로컬 모의 DB에서 실행한 [사례 판정표](../../qa/cases/storage.md)의 결과다. **Q**는 작업표에 기록된 verify.sql 롤백 결과의 검사명, **S**는 server-check.md §3의 실제 서버 결과다.
- **P**는 visual 워크트리 `Logs/visual-play/`의 격리 에디터 재생 기록이다. 저장소에는 없다. qa2·qa3은 2026-12-23, qa13·qa15·qa16은 2026-12-24 후보이며 게임 안에서 만든 포인터 입력을 썼다.

Q는 [PR #23](https://github.com/means-kim/Hephaestus-Forge/pull/23)의 STORAGE_OK, 강화 Q는 [강화 시험](../enhance/verify.sql)과 [ENHANCE_OK 기록](../enhance/tasks.md)이다.

## 남은 확인

사례 판정표의 미확인 37건 가운데 EX-04·12·16과 TC-20·21·30·42는 위 재생 기록으로 화면까지 확인했다. 나머지 30건은 아래 조작이 남아 있다.

- 안내와 선택: 보관·교체 불가 안내(EX-01·02), +99나 빈칸이 섞인 전체 선택(EX-09, TC-31·32), 보관한 +99의 판매 경고(EX-08, TC-33), 판매 취소(EX-17, TC-37), 대상 변경 뒤 화면 갱신(EX-19)
- 끌기: 빈 슬롯·점유 슬롯·모루·다른 슬롯·같은 슬롯에 놓기(EX-11, TC-38~41), 끄는 중 강화 입력(TC-43), 취소 전후 장비 ID 대조와 브라우저 밖에서 놓기(TC-44)
- 연출: 시간·이동·입자 색·불꽃·음향·반동(TC-45~50), 처리와 연출 중 입력 차단과 종료 후 조작(EX-13~15, TC-51·52)
- 강제 종료: 연출 중 종료 후 복구(EX-21, TC-55)

## 20.1. 기본 보관

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 1 | 최초 지급 단계와 동일한 장비를 보관할 수 없는가? | 통과 E Eligibility · Q BAD_ELIGIBILITY |
| 2 | 최초 지급 단계보다 낮은 장비를 보관할 수 없는가? | 통과 E Eligibility · Q BAD_ELIGIBILITY |
| 3 | 최초 지급 단계보다 높은 장비를 보관할 수 있는가? | 통과 E Eligibility · Q STORE |
| 4 | 장비 보관 후 신규 장비가 정상적으로 지급되는가? | 통과 Q STORE · 활성 ID 교체 |
| 5 | 보관 시 재화가 차감되지 않는가? | 통과 E StoreDoesNotApplySaleOrConsumeCurrency · C 보관 전후 골드·에테르 일치 |
| 6 | 최대 보관 수량이 5개로 제한되는가? | 통과 E ReadsStorageRuleFromMigration·InvalidSnapshotsAreRejected · Q FULL |
| 7 | 동일한 장비를 여러 개 보관할 수 있는가? | 통과 E SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · C 같은 +12 두 개의 고유 ID |
| 8 | 장비 보관 후 콤보가 초기화되는가? | 통과 S 보관·교체 · 강화 Q STORE |
| 9 | 보관 후 장비 귀속 일시 버프가 제거되는가? | 통과 Q STORE·SWAP99 · E OnlyLeavingBoundEffectsAreShown |

## 20.2. 자동 보관

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 10 | 목표 강화 단계에 정확히 도달하면 자동 보관되는가? | 통과 강화 Q STORE · E TargetCrossingAppliesEquipmentAndShopAfterStrike |
| 11 | 대성공으로 목표 단계를 초과해도 자동 보관되는가? | 통과 E TargetCrossingAppliesEquipmentAndShopAfterStrike +14→+17 · C 목표 +15 초과 자동 보관 |
| 12 | 가장 앞에 있는 빈 슬롯으로 보관되는가? | 통과 S 자동 보관 · E StoreButton |
| 13 | 빈 슬롯이 없으면 활성 장비가 자동 판매되는가? | 통과 강화 Q AUTO_SELL·AUTO_SHOP · S 자동 판매 |
| 14 | 99강에 도달하면 자동 보관되지 않는가? | 통과 강화 Q PAUSE · E ReachingAndReequippingFinalItemRequiresFinalInputEachTime |
| 15 | 99강에 도달하면 자동 판매되지 않는가? | 통과 강화 Q PAUSE·PAUSED_REJECT |
| 16 | 100강에 도달하면 엔딩이 우선하는가? | 통과 E FinalSendsPlayTimeAndLeavesRunOnlyAfterClear · 화면 엔딩 전환 |
| 17 | 목표 단계 이상에서 추가 강화 시 중복 자동 보관이 발생하지 않는가? | 통과 E AboveTargetResponseDoesNotStoreAgain · C 목표 +60에서 +61 진행 시 자동 처리 없음 |

## 20.3. 장비 교체

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 18 | 활성 장비와 보관 장비가 정상적으로 교체되는가? | 통과 Q SWAP99 · S 보관·교체 |
| 19 | 최초 지급 단계 이하 장비의 교체가 차단되는가? | 통과 E Eligibility·GuideExplainsUnavailableActionsAndKeys · C 교체 거절과 위치 보존 · 화면 안내 |
| 20 | 교체 확인 팝업이 출력되는가? | 통과 E SwapStopsWhenConfirmationIsNoLongerValid · P qa2-confirm, qa15-swap.png 두 장비의 그림·이름·단계·등급 |
| 21 | 교체 취소 시 모든 상태가 유지되는가? | 통과 E SwapStopsWhenConfirmationIsNoLongerValid 취소 · P qa2-cancel.png 취소 뒤 선택과 990G 유지, qa2-swap 재확인 후 교체 |
| 22 | 장비 고유 ID가 유지되는가? | 통과 Q SWAP99 · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory |
| 23 | 장비별 최고 강화 기록이 유지되는가? | 통과 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · C 새 실행의 현재·최고 단계와 이력 |
| 24 | 장비별 보호 사용 이력이 유지되는가? | 통과 Q SWAP99 R19 · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory |
| 25 | 교체 후 신규 장비가 추가 지급되지 않는가? | 통과 Q SWAP99 양쪽 ID · C 교체 재전송 후 신규 지급 없음 |
| 26 | 교체 후 콤보가 초기화되는가? | 통과 Q SWAP99 · S 교체 |
| 27 | 장착 유물이 유지되는가? | 통과 C 교체 전후 장착 유물 2종의 ID·충전·슬롯 일치 |

## 20.4. 판매

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 28 | 보관 장비를 개별 판매할 수 있는가? | 통과 C 보관품 단독 판매 수익과 빈칸 · 화면 단독 판매 |
| 29 | 선택 장비를 일괄 판매할 수 있는가? | 통과 S 일괄 판매 · C 선택 판매 재전송 · P qa2-bulk 5개 판매와 빈칸 5개 |
| 30 | 전체 선택 버튼이 정상적으로 동작하는가? | 통과 E SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · P qa2-all.png 버튼으로 5개 선택과 합계 67G |
| 31 | 빈 슬롯이 전체 선택에서 제외되는가? | 통과 E RestoresGapsAndExcludesFinalChallengeFromBatch·SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · 화면 빈칸이 섞인 전체 선택 |
| 32 | 99강 장비가 전체 선택에서 제외되는가? | 통과 E RestoresGapsAndExcludesFinalChallengeFromBatch·SellTests 일괄 판매 · C +99 포함 요청 거절 · 화면 +99가 섞인 전체 선택 |
| 33 | 고등급 장비 판매 확인이 정상적으로 작동하는가? | 통과 E SellTests 단계와 사라질 효과·CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment · P qa3-manual99.png 활성 +99 특별 경고 · 화면 보관 +99 판매 |
| 34 | 보관 장비 판매 후 활성 장비가 유지되는가? | 통과 C 단독 판매 후 활성 ID와 뒤 슬롯 유지 |
| 35 | 보관 장비 판매 후 강화 콤보가 유지되는가? | 통과 C 단독 판매 후 콤보 4 유지 |
| 36 | 판매 후 보관이 중복 지급 없이 처리되는가? | 통과 Q SALE·ROLLBACK · S 판매 후 보관 · E SaleBeforeStoreNotifiesShopOnlyAfterPaymentAndReplacement · C 동일 요청 재전송 · P qa2-sellconfirm, qa2-sellresume |
| 37 | 판매 취소 시 보관이 진행되지 않는가? | 통과 E CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment·CancelledFullSaleKeepsSelectionAndReplacesOldRejection · 화면 판매 취소 |

## 20.5. 드래그 앤 드롭

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 38 | 활성 장비를 빈 슬롯으로 이동할 수 있는가? | 통과 E Drop · 화면 활성 장비를 빈 슬롯에 놓기 |
| 39 | 사용 중인 슬롯으로 이동 시 교체 확인이 출력되는가? | 통과 E Drop · 화면 활성 장비를 점유 슬롯에 놓기 |
| 40 | 보관 장비를 모루로 이동할 수 있는가? | 통과 E Drop · 화면 보관 장비를 모루에 놓기 |
| 41 | 보관함 내부 장비 위치를 교환할 수 있는가? | 통과 Q MOVE · E Drop·MoveRequiresLoadedSlotsAndValidSourceAndDestination·MoveWaitsForServerAndKeepsCombo · C 교환·재전송과 복원 · 화면 슬롯 사이 끌기 |
| 42 | 잘못된 위치에 놓으면 원래 위치로 복귀하는가? | 통과 E Drop·RestoreCancelsDragWithoutWaitingForPointerUp·DragReturnsToSlotAfterResizeAndFocusLoss · P qa16-storage-drag 끄는 중 화면 크기를 바꾼 뒤 원위치 오차 0 |
| 43 | 드래그 중 강화가 발생하지 않는가? | 통과 E RestoreCancelsDragWithoutWaitingForPointerUp 공용 입력 잠금 · 화면 끄는 중 강화 입력 |
| 44 | 드래그 취소 시 장비가 복제되거나 사라지지 않는가? | 통과 E RestoreCancelsDragWithoutWaitingForPointerUp·RejectedSlotDropRestoresImageAndReleasesOnlyDragLock · P qa16-storage-drag 그림 복귀 · 화면 취소 전후 장비 ID 대조와 브라우저 밖에서 놓기 |

## 20.6. 게임필 및 입력

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 45 | 보관 연출이 0.2초 동안 재생되는가? | 부분 E ReadsStorageRuleFromMigration 0.2초·OutgoingItemArrivesBeforeSlotBounce · 화면 실측 |
| 46 | 교체 연출이 0.3초 동안 재생되는가? | 부분 E ReadsStorageRuleFromMigration 0.3초·OutgoingItemArrivesBeforeSlotBounce · 화면 실측 |
| 47 | 장비 이동 및 축소 애니메이션이 정상적으로 표시되는가? | 부분 E OutgoingItemArrivesBeforeSlotBounce 이동 진행도 · 화면 이동 경로와 축소 |
| 48 | 등급별 파티클 색상이 올바른가? | 미검 화면 · 등급 색상 |
| 49 | 모루 충돌 시 불꽃과 효과음이 출력되는가? | 미검 화면 · 모루 불꽃과 음향 |
| 50 | 슬롯 반동 및 발광이 정상적으로 표시되는가? | 미검 화면 · 반동과 발광 |
| 51 | 연출 중 모든 게임플레이 입력이 차단되는가? | 부분 E StorageAnimationBlocksMovesUntilBothInputLocksAreReleased·PressDuringSlotDropCannotClickOrMoveImageAfterReply · 화면 전체 입력 |
| 52 | 연출 종료 후 정상적으로 입력할 수 있는가? | 부분 E StorageAnimationBlocksMovesUntilBothInputLocksAreReleased·ImmediateRequestIgnoresLockedPressAndRunsOnceAfterNewPress · P qa15-swap 잠금 해제 뒤 새 클릭 · 화면 실제 연출 종료 후 조작 |

## 20.7. 데이터 및 예외 처리

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 53 | 게임 재실행 후 장비 위치가 유지되는가? | 통과 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · C 새 실행 이어하기의 5칸 위치 · 화면 프로세스 재실행 |
| 54 | 게임 재실행 후 장비 강화 단계가 유지되는가? | 통과 E ResumeFinalThenSyncLowerItemWithoutLosingTheStoredHistory · C 새 실행 이어하기의 5칸 단계 · 화면 프로세스 재실행 |
| 55 | 연출 중 강제 종료 시 데이터가 정상적으로 복구되는가? | 부분 E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · C 이어하기 응답 · 화면 연출 중 강제 종료 |
| 56 | 장비 복제 현상이 발생하지 않는가? | 통과 E InvalidSnapshotsAreRejected · S 순서 2 보관 동시 요청 · C 교체 재전송과 이어하기 뒤 ID 중복 없음 |
| 57 | 장비 유실 현상이 발생하지 않는가? | 통과 Q ROLLBACK · E RestoreAndReplaySwapPreserveGapsAndEquipmentHistory · C 교체 재전송과 이어하기 뒤 ID 집합 동일 |
| 58 | 재화 부족 상태에서도 보관 장비 판매가 가능한가? | 통과 C 골드·에테르 0에서 보관품 단독 판매 |
| 59 | 진행 가능한 행동이 존재하면 게임 오버가 발생하지 않는가? | 통과 C 보관 +99 교체가 가능하면 게임 오버 보류 |

## §18 예외 처리

아래 번호는 위 사례의 판정과 근거를 가리킨다.

| 원문 상황과 처리 | 대응 사례 또는 별도 검사 |
| --- | --- |
| 최초 지급 단계 이하 장비 보관 → 차단 및 안내 | 1·2 · E GuideExplainsUnavailableActionsAndKeys · 화면 안내 |
| 최초 지급 단계 이하 장비 교체 → 차단 및 안내 | 19 |
| 빈 슬롯 교체 요청 → 보관 입력 규칙 적용 또는 무시 | 통과 E Drop·RestoresGapsAndExcludesFinalChallengeFromBatch · C 빈 슬롯 교체 거절 |
| 가득 찬 상태에서 수동 보관 → 교체 또는 판매 선택 | 통과 E StoreButton · P qa13-full5.png 선택 화면 |
| 가득 찬 상태에서 자동 보관 → 활성 장비 자동 판매 | 13 |
| 99강 자동 보관 → 차단 | 14 |
| 99강 자동 판매 → 차단 | 15 |
| 99강 개별 판매 → 특별 확인 팝업 | 33 |
| 99강 일괄 판매 → 선택 제외 | 32 |
| 100강 보관 → 엔딩 우선 | 16 |
| 동일 슬롯으로 드래그 → 원래 위치 복귀 | 통과 E Drop · 화면 같은 슬롯에 놓기 |
| 유효하지 않은 위치에 드롭 → 원래 위치 복귀 | 42 |
| 장비 이동 중 중복 입력 → 입력 무시 | 통과 E SwapStopsWhenConfirmationIsNoLongerValid·PressDuringSlotDropCannotClickOrMoveImageAfterReply · 화면 실제 이동 중 입력 |
| 강화 연출 중 보관 → 입력 무시 | 부분 E TargetCrossingAppliesEquipmentAndShopAfterStrike · 화면 연출 중 보관 입력 |
| 판매 처리 중 교체 → 입력 무시 | 통과 E CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment·BulkConfirmationRejectsReentryAndCanRetryAfterCancel · 화면 판매 중 교체 입력 |
| 교체 확인 팝업 취소 → 기존 상태 유지 | 21 |
| 판매 확인 팝업 취소 → 기존 상태 유지 | 37 |
| 존재하지 않는 슬롯 접근 → 요청 무시 | 통과 E Drop·MoveRequiresLoadedSlotsAndValidSourceAndDestination · C 5번 인덱스 거절 |
| 처리 대상 장비가 변경됨 → 요청 취소 및 UI 갱신 | 통과 E SwapStopsWhenConfirmationIsNoLongerValid·RackClearsSingleAndBulkSelectionWhenEquipmentChanges · Q TARGET_CHANGED · 화면 갱신 |
| 보관 장비 전부 판매 → 빈 슬롯 유지 | 통과 E SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment · C 판매 후 빈칸 5개 · P qa2-bulk |
| 장비 이동 연출 중 강제 종료 → 확정 데이터 복구 | 55 |
| 재화 부족 → 실제 진행 가능 행동 확인 | 58·59 |
