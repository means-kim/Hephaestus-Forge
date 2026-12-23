# SHP-22 원문 QA 대응표

[원문](./spec-original.md) · [확정 기준](./spec-fixed.md) · [작업표](./tasks.md) · [롤백 시험](./verify.sql) · [실서버 검증](../../qa/server-check.md)

원문 순서로 번호를 붙였다. 판정은 적힌 범위에만 적용한다. 여러 판정이 있으면 뒤의 검사가 남아 있다.

- **통과**는 이전 실행 근거가 있다. E는 PR #36 시점의 EditMode 결과(257/257), Q는 작업표에 기록된 verify.sql 롤백 결과의 검사명, S는 server-check.md §3의 실제 서버 결과다. 신규 코드는 이 기록에 포함되지 않는다.
- **작성**은 이번에 추가하거나 변경한 EditMode 검사다. 실행하지 않았다. **부분**은 기존 검사가 일부 조건만 다룬다.
- **미검**은 직접 대응하는 자동 검사를 찾지 못했다. **서버**는 실제 거래·저장 판정, **화면**은 씬·입력·연출 확인이 필요하다. 모의 응답으로 서버 판정을 입증할 수 없다.

Q는 [PR #14](https://github.com/means-kim/Hephaestus-Forge/pull/14)의 SHOP_OK, R은 [PR #54](https://github.com/means-kim/Hephaestus-Forge/pull/54)의 [회생 롤백 시험](../game-flow/verify-recovery.sql)이다. §23.7은 [게임 진행 §3](../game-flow/spec-fixed.md)을 따른다. E50은 [PR #50 확인 댓글](https://github.com/means-kim/Hephaestus-Forge/pull/50)의 전체 EditMode 274건 통과 기록이다. PurchaseAwaitsEachPresentation과 EmptyCompletionsAreSkipped는 콜백 순서와 빈 이벤트 생략만 검사했다. 실제 클립은 미확인이다.

## 23.1. 상품 등장

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 1 | 최초 상품 3개가 정상 생성되는가? | 통과 S 첫 상점 |
| 2 | 최초 상점에 일반 유물 1개 이상이 등장하는가? | 통과 Q INITIAL · S 첫 상점 |
| 3 | 최초 에테르 획득 이후에도 일반 유물이 보장되는가? | 통과 Q AUTO · 확정 기준은 첫 유효 판매 |
| 4 | 동일 상점에 동일한 유물이 중복 등장하지 않는가? | 통과 S 첫 상점 · 부분 E RestoreRejectsBadSlotsAndLocks는 슬롯 검증 |
| 5 | 보유한 유물이 등장 후보에서 제외되는가? | 통과 Q OWNED |
| 6 | 제거 및 소모된 유물이 다시 등장할 수 있는가? | 미검 서버 · 제거·소모 후 후보 풀 재포함 |
| 7 | 강화 단계별 등장 확률이 적용되는가? | 통과 E BothEndsUseHighestLevel · Q LEVEL |
| 8 | 최고 강화 단계 하락 없이 확률 구간이 유지되는가? | 부분 E BothEndsUseHighestLevel · 서버 하락 후 최고 기록 전달 |
| 9 | 후보가 소진된 등급의 확률이 재분배되는가? | 통과 E BonusesPrecedeRedistribution · Q REDISTRIBUTION |
| 10 | 전설 유물 3개가 동시에 등장할 수 있는가? | 부분 E50 OnlyFreshLegendariesCount · 서버 추첨 자체 미검 |
| 11 | 동일 상품 목록의 반복이 방지되는가? | 부분 Q SET · 서버 동일 목록 재추첨 미검 |
| 12 | 재추첨 과정에서 무한 반복이 발생하지 않는가? | 부분 E50 OnlyFreshLegendariesCount 상한 20 설정 · 서버 종료 조건 미검 |

## 23.2. 자동 갱신

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 13 | +15 이상 정상 판매 시 자동 갱신되는가? | 부분 S +15 판매 및 자동 판매 · 서버 경계 재검 |
| 14 | +15 미만 판매 시 자동 갱신되지 않는가? | 부분 S +5 판매 · 서버 +14 미갱신 미검 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 15 | 무상 판매 시 갱신되지 않는가? | 통과 S 최초 단계 판매 |
| 16 | 보관 장비 판매에도 조건이 동일하게 적용되는가? | 부분 S 보관·판매 후 보관 · 서버 보관품 +14/+15 미검 |
| 17 | 일괄 판매 시 최대 한 번만 갱신되는가? | 미검 서버 · 여러 적격 장비 판매 후 버전 증가량 1 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 18 | 에테르 999개 상태에서도 정상 갱신되는가? | 미검 서버 · 999에서 지급 자격으로 판단 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 19 | 구매 완료 슬롯이 새로운 상품으로 변경되는가? | 부분 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 자동 재추첨 미검 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 20 | 자동 갱신 시 잠금 상품이 유지되는가? | 통과 Q AUTO · S 상점 잠금과 갱신 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 21 | NEW 표시가 정상적으로 활성화되는가? | 통과 Q AUTO · E AutoRefreshDoesNotOpenAndPopupReleasesOnlyItsOwnPause · 화면 배지 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 22 | 상점 최초 진입 시 NEW 표시가 제거되는가? | 부분 Q STALE_SEEN·SEEN · 작성 ShopMiniTests 버전별 표시 해제 · 서버 API-01 확인 요청 연결과 화면 확인 필요 |

## 23.3. 수동 새로고침

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 23 | 에테르 1개가 정상 차감되는가? | 통과 Q PAID · S 상점 잠금과 갱신 |
| 24 | 반복 새로고침 시 비용이 증가하지 않는가? | 부분 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice · 서버 반복 결제 |
| 25 | 에테르가 0개라면 새로고침이 차단되는가? | 통과 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice · 무료 횟수 예외 |
| 26 | 확인 팝업 없이 새로고침이 진행되는가? | 미검 화면 · 버튼에서 바로 갱신 |
| 27 | 잠금 상품이 있어도 비용이 동일한가? | 통과 Q PAID · 통과 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice |
| 28 | 자동 갱신과 동일한 확률 규칙을 사용하는가? | 부분 Q LEVEL·AUTO·PAID · 서버 공통 분포 대조 |
| 29 | 새로고침 연출 중 중복 입력이 차단되는가? | 통과 E RefreshBlocksMovesUntilAnimationEnds · 화면 실제 연타 |
| 30 | 갱신 실패 시 에테르가 차감되지 않는가? | 통과 Q SHORT_POOL_CHANGED |

## 23.4. 상품 잠금

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 31 | 상품 1개를 무료로 잠글 수 있는가? | 부분 S 상점 잠금과 갱신 · 서버 잠금 전후 잔액 |
| 32 | 두 번째 상품 잠금 시 기존 잠금이 해제되는가? | 부분 S 한 칸 제한 · 서버 두 번째 잠금 위치 전환 |
| 33 | 구매 완료 상품을 잠글 수 없는가? | 통과 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 거절 확인 |
| 34 | 잠금 상품 구매 이후 자동 해제되는가? | 미검 서버 · 잠긴 상품 구매 직후 슬롯 검사 |
| 35 | 상점 종료 후 잠금 상태가 유지되는가? | 통과 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice |
| 36 | 잠금 상품이 갱신 과정에서 중복 생성되지 않는가? | 부분 Q AUTO·PAID · 서버 잠금 ID 중복 수 확인 · 작성 SaleRefreshAtEtherCapReplacesPurchasedSlotAndKeepsLockedOffer (응답 반영만) |
| 37 | 신규 회차에서 잠금 상태가 초기화되는가? | 부분 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 새 회차 초기화 |

## 23.5. 상품 구매

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 38 | 일반 구매 시 정확한 가격이 차감되는가? | 통과 S 구매와 교체 구매 |
| 39 | 빈 슬롯이 있다면 즉시 장착되는가? | 부분 E PurchaseUpdatesAllManagersBeforeAnimation · 서버 첫 빈 칸 |
| 40 | 구매 이후 상점 팝업이 유지되는가? | 통과 E PurchaseUpdatesAllManagersBeforeAnimation · 화면 유지 |
| 41 | 구매 완료 상품이 흑백으로 표시되는가? | 작성 ShopProductView 구매 완료 재질·도장 전환 · 화면 흑백 재질 연결 확인 필요 |
| 42 | 하나의 상점에서 3개 상품을 모두 구매할 수 있는가? | 부분 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 연속 세 번 구매 |
| 43 | 동일한 상품을 다시 구매할 수 없는가? | 통과 Q DUPLICATE_PURCHASE · 통과 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun |
| 44 | 교체 구매 시 반환 금액이 정상 적용되는가? | 통과 Q REPLACE · S 구매와 교체 구매 |
| 45 | 빈 슬롯이 있어도 재화 부족 시 교체할 수 있는가? | 통과 E NetSettlementAndFiveCardStates |
| 46 | 반환 금액이 구매 가격보다 높으면 차액이 지급되는가? | 통과 E NetSettlementAndFiveCardStates · Q REPLACE |
| 47 | 구매 취소 시 기존 유물이 유지되는가? | 부분 E RejectedPurchaseDoesNotPlayOrConsumeSlot · S 교체 구매 실패 · 화면 취소 |

## 23.6. 시너지 연동

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 48 | 시너지 완성 가능 상품이 강조되는가? | 부분 E ShopUseCasesPreviewWithoutChangingEquipmentOrDiscovery · 화면 강조 |
| 49 | 교체 대상에 따라 완성 여부가 변경되는가? | 부분 E MissingRelicCanCompleteTwoButReplacementCanBreakOne · 통과 E50 ReplacementRequiresCurrentEquipmentAndSettlement |
| 50 | 신규 활성화 시너지가 정상적으로 적용되는가? | 통과 E PurchaseAndReloadSeparateFirstCompletionFromReactivation · 화면 연출 |
| 51 | 해제되는 시너지 목록이 정확한가? | 통과 E PreviewSeparatesMaintainedAndLost |
| 52 | 인접 유물 효과 비교가 정확한가? | 통과 E MovingAmplifierShortensPeriodWithoutGrantingStock · 화면 비교값 |
| 53 | 최초 시너지 연출과 재활성화 연출이 구분되는가? | 부분 E PurchaseAndReloadSeparateFirstCompletionFromReactivation · 화면 두 연출 |

## 23.7. 긴급 구제

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 54 | 꺼지지 않는 불씨 구매 가능 시 게임 오버가 보류되는가? | 통과 R R08·BUY_R08·CERTAIN_FIRST |
| 55 | 비용 감소 이후 강화가 가능하면 게임 오버가 보류되는가? | 통과 R MOVE·MOVED · R02 인접 증폭으로 비용 감소 |
| 56 | 반환 금액을 이용한 구제 가능성을 검사하는가? | 통과 R FREE_REPLACE·REFUND_ONLY·REPLACE_THEN_REFRESH |
| 57 | 강화 비용 증가 유물 교체 효과를 반영하는가? | 통과 R R19·REPLACE_R19 |
| 58 | 에테르 2개 이상이면 긴급 새로고침이 가능한가? | 통과 R PAID_REFRESH·FREE_REFRESH·FREE_NO_ETHER · 고정 2개 대신 무료·유료 비용과 구매 여력 판정 |
| 59 | 새로고침 이후 구제 가능성을 다시 확인하는가? | 통과 R GAME_OVER·TWICE · 화면 갱신 직후 안내 복귀 확인 |
| 60 | 구매 불가능한 상품으로 게임 오버가 무한 보류되지 않는가? | 통과 R USELESS_SHOP · 구매해도 강화할 수 없는 경우 |
| 61 | 긴급 구제 중 상점 종료 시 확인 팝업이 표시되는가? | 확정본 §3 변경 · 닫기는 포기가 아니다. 화면에서 회생 안내 복귀와 별도 포기 확인 필요 |
| 62 | 위험한 구매 전에 경고가 출력되는가? | 통과 R LAST_CHANCE · 작성 LastChanceRequiresConfirmationForCurrentShop·SafeRefreshSkipsWarningAndDoesNotQueueAnotherClick·MissingLastChanceResultCancelsWithoutPromptAndAllowsRetry·UnverifiedLastChanceStopsShopAction · 서버 #68 구매·갱신 위험 판정 true 미확인 · 화면 실제 경고 확인 |

## 23.8. UI 및 게임필

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 63 | 메인 화면 축소 상품이 정상적으로 표시되는가? | 작성 ShopMiniTests 가격·잠금·구매·후보·NEW 구분 · 화면 아이콘과 반동 확인 필요 |
| 64 | 상점 팝업의 화면 크기가 적절한가? | 미검 화면 · 팝업 크기와 해상도 |
| 65 | 상품별 가격 및 효과가 정확한가? | 부분 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice · 화면 가격과 효과 |
| 66 | 구매 불가 상품 가격이 붉은색으로 표시되는가? | 부분 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice · 화면 TMP 색상 |
| 67 | 부족한 에테르 수량이 올바른가? | 통과 E NetSettlementAndFiveCardStates · 통과 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice |
| 68 | 상품 등급별 테두리가 구분되는가? | 작성 ShopProductView 등급 색상 반영 · 화면 확인 필요 |
| 69 | 잠금 상태 사슬 및 봉인 문양이 출력되는가? | 작성 ShopProductView 잠금 장식 전환 · 화면 사슬·봉인 연결 필요 |
| 70 | 에테르 분해 및 재생성 연출이 정상 작동하는가? | 부분 E50 OnlyFreshLegendariesCount · 화면 일반 분해와 재생성 |
| 71 | 전설 유물이 마지막에 강조되는가? | 부분 E50 OnlyFreshLegendariesCount · 화면 전설 강조 시점 |
| 72 | 전설 유물 3개 등장 전용 연출이 작동하는가? | 부분 E50 OnlyFreshLegendariesCount · 화면 전용 클립 |
| 73 | 구매 완료 도장 연출이 재생되는가? | 부분 E50 PurchaseAwaitsEachPresentation · 화면 구매 도장 |
| 74 | 상점 종료 이후 BGM 음량이 복구되는가? | 통과 E LeavingWithShopOpenReleasesPopupAndAllowsResume · 화면 실제 음향 |
| 75 | 연출 종료 이후 입력이 정상적으로 복구되는가? | 통과 E RefreshBlocksMovesUntilAnimationEnds·InterruptedAnimationReleasesOnlyShopLock · 통과 E50 InterruptedPurchaseStopsBeforeNextPresentation |

## 23.9. 데이터 저장

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 76 | 게임 재실행 이후 상품 목록이 유지되는가? | 부분 S 새 실행 이어하기 · 서버 전체 상품 ID 대조 |
| 77 | 상품별 구매 완료 상태가 유지되는가? | 부분 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 재로그인 |
| 78 | 마지막 저장 시점의 잠금 상태가 복구되는가? | 통과 S 새 실행 이어하기 |
| 79 | 구매 연출 중 강제 종료해도 유물이 중복 지급되지 않는가? | 부분 S 순서 2 동일 구매 재전송 · 통과 E50 InterruptedPurchaseStopsBeforeNextPresentation · 서버 강제 종료 |
| 80 | 새로고침 중 강제 종료해도 재화가 복구되지 않는가? | 부분 E DetachedRefreshAppliesReplyWithoutPlayingEffects · 서버 차감 후 재접속 |
| 81 | 누적 구매 및 새로고침 통계가 정확한가? | 부분 E50 LockAndRefreshCountersSurviveReopenWithoutChangingPrice·SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 누계 검산 |
| 82 | 동일 회차 이어하기에서 최초 상품이 다시 생성되지 않는가? | 부분 S 새 실행 이어하기 · 서버 목록과 버전 비교 |
| 83 | 회차 종료 시 상품 데이터가 정상 초기화되는가? | 부분 E50 SoldOutShopRejectsStaleBuyAndLockUntilNextRun · 서버 종료 후 재시작 |

## §21 예외 처리

아래 번호는 위 사례의 판정과 근거를 가리킨다.

| 원문 상황과 처리 | 대응 사례 또는 별도 검사 |
| --- | --- |
| 상품 3개 모두 구매 → 구매 완료 상태 유지 | 42 |
| 구매 완료 상품 재구매 → 차단 | 43 |
| 구매 완료 상품 잠금 → 차단 | 33 |
| 동일 유물 중복 등장 → 재선정 | 4 · 서버 재선정 미검 |
| 보유 유물 등장 → 후보 제외 | 5 |
| 특정 등급 후보 소진 → 확률 재분배 | 9 |
| 이전과 완전히 동일한 상품 → 재추첨 | 11 |
| 잠금 상품 존재 → 해당 슬롯 유지 | 20 |
| 잠금 상품 변경 → 기존 잠금 자동 해제 | 32 |
| 에테르 부족 → 구매 버튼 비활성화 | 66 · 화면 버튼 |
| 반환금으로 구매 가능 → 교체 구매 제공 | 45 |
| 빈 슬롯 존재 및 재화 부족 → 교체 구매 허용 | 45 |
| 구매 비용보다 반환량이 높음 → 차액 정상 지급 | 46 |
| 반환 결과 999 초과 → 재화 상한 적용 | 통과 E NetSettlementAndFiveCardStates |
| 일괄 판매 → 자동 갱신 최대 1회 | 17 |
| 에테르 최대치에서 판매 → 지급 자격 충족 시 갱신 | 18 |
| 무상 판매 → 자동 갱신 미발생 | 15 |
| 상점 재진입 → 기존 상품 유지 | 35 |
| 새로고침 비용 부족 → 새로고침 차단 | 25 |
| 상품 생성 실패 → 에테르 미차감 | 30 |
| 구매 중 중복 입력 → 입력 차단 | 통과 E PurchaseUpdatesAllManagersBeforeAnimation |
| 새로고침 중 중복 입력 → 입력 차단 | 29 |
| 시너지 완성 가능 상품 등장 → 전용 강조 | 48 |
| 긴급 구제 상품 존재 → 게임 오버 보류 | 54~60 |
| 긴급 구제 중 상점 종료 → 게임 종료 확인 | 61 |
| 구제 가능성을 잃는 구매 → 경고 후 허용 | 62 |
| 구매 연출 중 강제 종료 → 확정 데이터 복구 | 79 |

## §23.4 잠금 후속 검사

아래는 모의 응답에 대한 EditMode 검사로, Unity 확인 전이다. 실제 차감과 서버 저장은 별도 확인이 필요하다.

| 사례 | 작성한 검사 | 확인할 동작 |
| --- | --- | --- |
| 31·32·35 | LockTransferRejectsStaleClicksAtSameShopVersion | 응답 전 기존 잠금 유지, 두 번째 상품으로 잠금 이동, 잔액 유지, 닫고 열어도 한 칸만 잠금. 같은 상품 버전의 이전 카드에서 요청을 다시 보내지 않는다. |
| 32·35 | RejectedUnlockLeavesTheOriginalLockAndReleasesInput | 해제 거절 시 원래 잠금 유지와 입력 복구 |
| 34 | PurchaseUpdatesAllManagersBeforeAnimation | 응답 전에는 잠긴 채로 두고, 구매 성공 연출 전에 구매 완료와 잠금 해제를 함께 반영 |
