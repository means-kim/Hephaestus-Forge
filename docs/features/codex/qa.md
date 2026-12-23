# CDX-36 원문 QA 대응표

[원문](./spec-original.md) · [확정 기준](./spec-fixed.md) · [작업표](./tasks.md) · [롤백 시험](./verify.sql) · [실서버 검증](../../qa/server-check.md)

원문 순서로 번호를 붙였다. 판정은 적힌 범위에만 적용한다. 여러 판정이 있으면 뒤의 검사가 남아 있다.

- **통과**는 이전 실행 근거가 있다. E는 PR #36 시점의 EditMode 결과(257/257), Q는 작업표에 기록된 verify.sql 롤백 결과의 검사명, S는 server-check.md §3의 실제 서버 결과다. 신규 코드는 이 기록에 포함되지 않는다.
- **작성**은 이번에 추가하거나 변경한 EditMode 검사다. 실행하지 않았다. **부분**은 기존 검사가 일부 조건만 다룬다.
- **미검**은 직접 대응하는 자동 검사를 찾지 못했다. **서버**는 실제 거래·저장 판정, **화면**은 씬·입력·연출 확인이 필요하다. 모의 응답으로 서버 판정을 입증할 수 없다.

Q는 [PR #19](https://github.com/means-kim/Hephaestus-Forge/pull/19)의 CODEX_OK, 상점·보관함 Q는 [상점](../shop/verify.sql)과 [보관함](../storage/verify.sql) 시험이다. [확정본 §1~11 대응표](./tasks.md#cdx-36-검증-대응표)와 함께 읽는다. §9의 구매 순서는 [PR #50](https://github.com/means-kim/Hephaestus-Forge/pull/50)의 PurchaseAwaitsEachPresentation으로 콜백을 검사했다. 실제 클립은 미확인이다.

## 23.1. 장비 도감

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 1 | 최초 +0 장비가 자동 등록되는가? | 통과 Q FIRST |
| 2 | 최초 장비에서 영구 골드 보상이 발생하지 않는가? | 통과 Q FIRST 골드 보너스 0 |
| 3 | 직접 강화로 해당 단계 도달 시 등록되는가? | 통과 Q RANGE |
| 4 | +13에서 +26까지 상승하면 +15, +20, +25 장비가 모두 등록되는가? | 통과 Q RANGE · EQ-004~006 |
| 5 | S05 계승 장비가 자동 등록되지 않는가? | 통과 Q DUPLICATE_OR_INHERIT · 서버 S05 실거래 추가 |
| 6 | 미등록 하위 구간이 잘못 등록되지 않는가? | 통과 Q RANGE · 최초 +40에서 +38→+46은 +45만 |
| 7 | 장비 파괴 이후 등록 기록이 유지되는가? | 부분 S 파괴·이어하기 · 서버 장비 도감 전후 비교 |
| 8 | 장비 판매 및 교체 이후 등록 기록이 유지되는가? | 부분 보관함 Q CODEX_CHANGED · 서버 장비 단독 판매 |
| 9 | 장비 전체 등록 시 추가 골드 합계가 2,000G인가? | 통과 Q EQ_COMPLETE · E GrowthLimitsAndOrder |

## 23.2. 유물 도감

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 10 | 상점 등장 시 발견 상태가 되는가? | 통과 Q DISCOVERY·LOST_DISCOVERY |
| 11 | 발견 상태에서 원본 이미지가 공개되지 않는가? | 통과 E DiscoveryDoesNotRevealArtworkOrLore · 화면 원본 숨김 |
| 12 | 최초 구매 시 등록되는가? | 통과 Q DUAL · S 구매와 교체 구매 |
| 13 | 재구매 시 추가 보상이 발생하지 않는가? | 부분 Q GRANTED_TWICE · 서버 동일 유물 재구매 |
| 14 | 등급별 가중치가 정상 적용되는가? | 통과 E CatalogMatchesSource·GrowthRowsUseRuleLimitsAndUnroundedWeights · Q WEIGHTS |
| 15 | 희귀 등장 확률이 최대 10%p 증가하는가? | 통과 Q DUAL·WEIGHTS |
| 16 | 전설 등장 확률이 최대 5%p 증가하는가? | 통과 Q DUAL·WEIGHTS |
| 17 | 모든 상점 등장 확률 합계가 100%인가? | 통과 E BonusesPrecedeRedistribution · Q WEIGHTS |
| 18 | 기존 상점 상품이 변경되지 않는가? | 미검 서버 · 도감 성장 직후 기존 목록 대조. Q RETROACTIVE는 재화만 확인 |
| 19 | 잠금 상품이 유지되는가? | 부분 상점 Q AUTO·PAID · S 잠금과 갱신 · 서버 보상 동시 발생 |

## 23.3. 시너지 도감

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 20 | 구성 유물 1개 획득으로 관련 시너지를 발견하는가? | 통과 [시너지 롤백](../relic-synergy/verify.sql) discover · [PR #8](https://github.com/means-kim/Hephaestus-Forge/pull/8) |
| 21 | 한 개의 유물로 여러 관련 시너지를 발견할 수 있는가? | 통과 시너지 롤백 discover · S01·S06 동시 발견 |
| 22 | 서로 다른 플레이의 유물 기록만으로 등록되지 않는가? | 미검 서버 · 이전 회차 재료가 남아도 현재 조합 없으면 등록 금지 |
| 23 | 실제 활성화 시 최초 등록되는가? | 통과 Q DUAL |
| 24 | 시너지 해제 시 등록 기록이 유지되는가? | 부분 E PurchaseAndReloadSeparateFirstCompletionFromReactivation · 서버 해제 후 재조회 |
| 25 | 재활성화 시 추가 보상이 발생하지 않는가? | 부분 E PurchaseAndReloadSeparateFirstCompletionFromReactivation · 서버 재활성화 보상 0 확인 |
| 26 | 전체 등록 시 시작 에테르가 8개인가? | 통과 Q DUAL·NEXT_RUN |

## 23.4. 버프 도감

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 27 | 최초 버프 획득 시 등록되는가? | 통과 Q BUFF_GROUP · S 파괴 |
| 28 | 버프 8종만 전체 수집률에 반영되는가? | 통과 Q BUFF_GROUP·DUPLICATE_BUFF·ALL · 작성 BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels |
| 29 | 실제 획득한 레벨이 정확하게 기록되는가? | 통과 Q LEVELS |
| 30 | 높은 레벨을 먼저 획득해도 낮은 레벨이 자동 등록되지 않는가? | 통과 Q LEVELS · B02는 5만 |
| 31 | 최고 획득 레벨이 정상 갱신되는가? | 부분 Q LEVELS · 서버 낮은 레벨 이후 최고치 갱신 |
| 32 | 모든 버프 등록 시 지속 효과가 25% 증가하는가? | 통과 Q ALL · 작성 BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels |
| 33 | 2.5회가 3회로 계산되는가? | 작성 GrowthRoundsUsesWithoutChangingBaseRules B05 · 서버 지급 검산 |
| 34 | 12.5회가 13회로 계산되는가? | 작성 GrowthRoundsUsesWithoutChangingBaseRules B01 · 서버 지급 검산 |
| 35 | B04와 B07의 효과가 변경되지 않는가? | 작성 BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels · 서버 B04·B07 기존 효과와 대조 |
| 36 | 신규 버프 일괄 등록 후 동일 성장 수치가 적용되는가? | 부분 Q BUFF_GROUP · 작성 BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels · 서버 동일 지급 묶음 확인 |
| 37 | Lv.5 전체 획득에 추가 보상이 발생하지 않는가? | 작성 BuffPageUsesOneGrowthSnapshotAndPreservesAcquiredLevels · 서버 보너스 재지급 미검 |

## 23.5. 영구 성장

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 38 | 최초 시작 골드가 1,000G인가? | 통과 Q BASE_BALANCE · S 첫 회차 |
| 39 | 전체 도감 완성 이후 시작 골드가 5,000G인가? | 통과 Q NEXT_RUN |
| 40 | 전체 도감 완성 이후 시작 에테르가 8개인가? | 통과 Q NEXT_RUN |
| 41 | 무료 새로고침 최대 횟수가 2회인가? | 통과 Q ALL·NEXT_RUN |
| 42 | 무료 새로고침이 에테르보다 우선 소모되는가? | 통과 Q FREE_FIRST |
| 43 | 게임 도중 보상 획득 시 증가분만 지급되는가? | 통과 Q GRANTED_TWICE |
| 44 | 잔여 무료 새로고침 횟수가 이월되지 않는가? | 통과 Q NEXT_RUN |
| 45 | 반복 로그인으로 중복 보상이 발생하지 않는가? | 부분 Q GRANTED_TWICE · S 새 실행 이어하기 · 서버 반복 로그인 확인 |
| 46 | 게임 오버 이후 영구 성장 효과가 유지되는가? | 부분 Q NEXT_RUN · 서버 게임 오버 이후 새 회차 |

## 23.6. UI 및 UX

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 47 | B 단축키로 도감을 열고 닫을 수 있는가? | 미검 화면 · B 키와 입력 포커스 |
| 48 | ESC 및 X 버튼이 정상적으로 동작하는가? | 미검 화면 · ESC 및 닫기 버튼 |
| 49 | 최초 표지 연출이 1.5초 동안 재생되는가? | 작성 ReopeningRestoresCoverBookmarkAndOnlyUnconfirmedReads · 화면 최초 1.5초 실측 |
| 50 | 재진입 시 마지막 카테고리가 표시되는가? | 부분 E ExitDuringSaveWaitsForNewBookmarkAndReadIds · 작성 ReopeningRestoresCoverBookmarkAndOnlyUnconfirmedReads |
| 51 | 페이지당 최대 12개 카드가 정상 표시되는가? | 통과 E CatalogMatchesSource·ReadingPageOneClearsExistingSecondPageButNotOtherCategories · 화면 배치 |
| 52 | 마우스 휠과 방향키로 페이지 이동이 가능한가? | 미검 화면 · 휠 및 방향키 |
| 53 | 미발견 콘텐츠 정보가 제한되는가? | 통과 E ReadingPageOneClearsExistingSecondPageButNotOtherCategories · 화면 실루엣 |
| 54 | 관련 유물 및 시너지 이동이 정상적인가? | 통과 E LinkUsesSameDisclosureAndOnlyDisplayedCategoryIsRead · 화면 이동 |
| 55 | 연관 이동으로 미발견 정보가 노출되지 않는가? | 통과 E LinkUsesSameDisclosureAndOnlyDisplayedCategoryIsRead |
| 56 | 카테고리 진입 시 해당 NEW 표시가 일괄 해제되는가? | 통과 E ReadingPageOneClearsExistingSecondPageButNotOtherCategories · Q SEEN · 작성 LateActionSnapshotCannotUndoConfirmedReadingOrHideNewRegistration (저장 뒤 늦은 응답) |
| 57 | 도감 이용 중 시간형 버프가 정지하는가? | 통과 E ShopCompletionAndReadingPauseOnlyActiveTimeAndBlockOtherActions |
| 58 | 도감 이용 중 플레이 시간이 정지하는가? | 통과 E ShopCompletionAndReadingPauseOnlyActiveTimeAndBlockOtherActions · 실제 플레이만 정지 |

## 23.7. 연출

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 59 | 일반 등록 연출이 강화 입력을 차단하지 않는가? | 통과 E RegistrationDoesNotBlockAndResumeDoesNotReplay · 일반 등록은 차단하지 않음 |
| 60 | 일반 등록 연출이 1초 동안 재생되는가? | 통과 E RegistrationDoesNotBlockAndResumeDoesNotReplay · 화면 1초 실측 |
| 61 | 다중 등록 연출이 정상 통합되는가? | 통과 E DoubleCompletionIsOneUnskippablePresentationAndReplayIsIgnored · 작성 DestructionBuffOnlyPausesForCompletion |
| 62 | 카테고리 완성 연출이 3초 동안 재생되는가? | 통과 E DoubleCompletionIsOneUnskippablePresentationAndReplayIsIgnored · 화면 3초 실측 |
| 63 | 전체 완성 연출이 5초 동안 재생되는가? | 통과 E AllCompletionIncludesCategoriesAndReleasesTimersOnInterruption · 화면 5초 실측 |
| 64 | 카테고리 및 전체 완성 연출을 스킵할 수 없는가? | 부분 E DoubleCompletionIsOneUnskippablePresentationAndReplayIsIgnored · 화면 스킵 불가 확인 |
| 65 | +100 강화 성공 후 도감 완성 및 엔딩 순서가 정상적인가? | 부분 E FinalSendsPlayTimeAndLeavesRunOnlyAfterClear · 화면 도감 완료 후 엔딩 호출 확인 |
| 66 | 파괴 버프 지급 후 도감 연출 동안 버프 시간이 유지되는가? | 작성 DestructionBuffOnlyPausesForCompletion · 일반 등록은 B02 진행, 완성만 정지 |
| 67 | 전체 도감 완성 후 표지 외형이 변경되는가? | 미검 화면 · 완성 표지와 재시작 복원 |

## 23.8. 데이터 저장

| 번호 | 원문 사례 | 판정과 근거 · 남은 확인 |
| --- | --- | --- |
| 68 | 신규 등록 시 즉시 저장되는가? | 통과 Q DUAL·PARTIAL_PURCHASE · S 구매·파괴 · 서버 모든 원인 거래 확인 |
| 69 | 저장 이후 등록 기록이 정상 복구되는가? | 통과 Q NEXT_RUN · S 새 실행 이어하기 |
| 70 | 영구 성장 수치가 등록 데이터를 기준으로 재계산되는가? | 통과 Q EQ_COMPLETE·WEIGHTS·ALL·NEXT_RUN |
| 71 | 연출 도중 종료해도 등록 및 보상이 유지되는가? | 부분 E AllCompletionIncludesCategoriesAndReleasesTimersOnInterruption · 서버 강제 종료 후 보상 재조회 |
| 72 | 연출 도중 종료 후 재접속 시 연출이 반복되지 않는가? | 통과 E RegistrationDoesNotBlockAndResumeDoesNotReplay · 화면 강제 종료 재접속 |
| 73 | 도감 단독 초기화가 제공되지 않는가? | 부분 Q GRANTS·RLS · 화면 단독 초기화 진입점 없음 확인 |
| 74 | 전체 게임 데이터 초기화 시 모든 도감 기록이 제거되는가? | 미검 서버 · 전용 계정 전체 초기화 시에만 확인 |
