using System;
using System.Linq;

// 확정된 강화 결과를 공통 게임필 입력으로 바꾼다. 유물, 버프와 시너지의 슬롯 연출은 각 화면이 재생한다.
public static class EnhanceFeelInput
{
    // 응답을 먼저 반영하는 일반 강화도 있으므로 이전 최고 단계는 부르는 쪽이 따로 기억해 넘긴다.
    public static GameFeelInput Create(
        EnhancePresentationPlan plan, string runId, string requestId, int beforeHighest)
    {
        EnhanceResultDto result = plan.Result;
        int highest = Math.Max(beforeHighest, result.LevelAfter);
        return new GameFeelInput(
            runId, requestId, GetResult(plan), GetEvents(plan, highest > beforeHighest),
            equipmentId: result.EquipmentId.ToString(), beforeLevel: result.LevelBefore, level: result.LevelAfter,
            beforeCombo: result.PreviousCombo, combo: result.NewCombo, beforeHighest: beforeHighest, highest: highest);
    }

    private static GameFeelResult GetResult(EnhancePresentationPlan plan)
    {
        if (plan.Protection != ProtectionKind.None)
        {
            return plan.Protection == ProtectionKind.DropReplacement ? GameFeelResult.Replaced : GameFeelResult.Protected;
        }

        return plan.ResultType switch
        {
            EnhanceResultType.GreatSuccess => GameFeelResult.GreatSuccess,
            EnhanceResultType.Success => GameFeelResult.Success,
            EnhanceResultType.Failure => GameFeelResult.Failure,
            EnhanceResultType.Slip => GameFeelResult.Slip,
            EnhanceResultType.GreatFailure => GameFeelResult.GreatFailure,
            EnhanceResultType.Destruction => GameFeelResult.Destroyed,
            _ => throw new ArgumentOutOfRangeException(nameof(plan))
        };
    }

    private static GameFeelEvent GetEvents(EnhancePresentationPlan plan, bool isRecord)
    {
        EnhanceResultDto result = plan.Result;
        // 10단위 구간은 도전에 실패해도 오므로 오른 때만 성장으로 본다.
        bool isRaised = result.LevelAfter > result.LevelBefore;
        bool acquired = result.BuffEvents?.Any(item => item.Type == "acquire") == true;
        return Pick(GameFeelEvent.Final, result.IsFinal)
            | Pick(GameFeelEvent.Guaranteed, plan.Impact == EnhanceImpact.Guaranteed)
            | Pick(GameFeelEvent.Birth, result.IsCleared)
            | Pick(GameFeelEvent.Growth, isRaised && result.Evolution.FirstReachedIndices.Length > 0)
            | Pick(GameFeelEvent.Milestone, isRaised && result.Special.Boundaries.Length > 0)
            | Pick(GameFeelEvent.Record, isRecord)
            | Pick(GameFeelEvent.Combo, plan.EntryTier > 0)
            | Pick(GameFeelEvent.Blessing, result.IsDestroyed && acquired)
            | GetCodexEvents(result.CodexEvents ?? Array.Empty<CodexEventDto>());
    }

    private static GameFeelEvent GetCodexEvents(CodexEventDto[] events)
    {
        return Pick(GameFeelEvent.Registration, events.Any(item => item.RegisteredIds?.Length > 0))
            | Pick(GameFeelEvent.Category, events.Any(item => item.CompletedCategories?.Length > 0))
            | Pick(GameFeelEvent.FullCodex, events.Any(item => item.IsComplete));
    }

    private static GameFeelEvent Pick(GameFeelEvent flag, bool isOn)
    {
        return isOn ? flag : GameFeelEvent.None;
    }
}
