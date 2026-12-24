using System;
using System.Reflection;
using System.Runtime.Serialization;
using NUnit.Framework;

// 강화 응답의 요청 ID가 공통 게임필까지 그대로 전달되는지 확인한다.
public class WatchGameFeelTests
{
    [Test]
    public void 같은_응답은_한_번만_새_요청은_따로_재생한다()
    {
        var feel = new GameFeelUseCase(new GameFeelManager());
        var effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
        var run = (RunManager)FormatterServices.GetUninitializedObject(typeof(RunManager));
        typeof(RunManager).GetField("<Run>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(run, new RunSummaryDto { RunId = "run" });
        var state = (RunStateManager)FormatterServices.GetUninitializedObject(typeof(RunStateManager));
        new WatchGameFeelUseCase(feel, effects, run, state);
        int count = 0;
        feel.Requested += _ => count++;
        Raise(run, nameof(RunManager.Entered));

        Strike(effects, "first");
        int cancellations = 0;
        feel.Cancelled += () => cancellations++;
        Raise(effects, nameof(PlayEnhanceEffectUseCase.Cancelled));
        Assert.That(cancellations, Is.EqualTo(1));
        Strike(effects, "first");
        Assert.That(count, Is.EqualTo(1));

        Strike(effects, "second");
        Assert.That(count, Is.EqualTo(2));
    }

    // 재전송된 응답은 계획 객체가 새로 만들어지므로 매번 새 계획을 넘긴다.
    private static void Strike(PlayEnhanceEffectUseCase effects, string requestId)
    {
        var result = new EnhanceResultDto
        {
            InitialResult = "failure",
            LevelBefore = 20,
            LevelAfter = 20,
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
        };
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 20, 20);
        Raise(effects, nameof(PlayEnhanceEffectUseCase.StrikeRequested),
            new EnhancePresentationPlan(result, diff, 0, requestId: requestId));
    }

    private static void Raise(object target, string name, params object[] arguments)
    {
        var handler = (Delegate)target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        handler.DynamicInvoke(arguments);
    }
}
