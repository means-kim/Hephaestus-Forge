using System;
using System.Reflection;
using NUnit.Framework;

public class ForgeCueTests
{
    [TestCase(4, 5, null, false, 1)]
    [TestCase(14, 20, null, false, 1)]
    [TestCase(5, 6, null, false, 0)]
    [TestCase(20, 14, null, false, 0)]
    [TestCase(4, 5, "stored", false, 0)]
    [TestCase(4, 5, "sold", false, 0)]
    [TestCase(99, 100, null, true, 0)]
    public void QuenchFollowsRaisedAppearanceOnce(int before, int after, string action, bool final, int expected)
    {
        var effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
        var cues = new WatchForgeCueUseCase(effects, new EquipmentManager(EquipmentTestData.CreateMasterData()));
        int quenched = 0;
        cues.Quenched += () => quenched++;
        for (int i = 0; i < 2; i++)
        {
            var plan = CreatePlan(before, after, action, final);
            Raise(effects, nameof(PlayEnhanceEffectUseCase.ResultRequested), plan);
        }
        Assert.AreEqual(expected, quenched);
    }

    private static EnhancePresentationPlan CreatePlan(int before, int after, string action, bool final)
    {
        var result = new EnhanceResultDto
        {
            InitialResult = after > before ? "success" : "slip",
            LevelBefore = before,
            LevelAfter = after,
            IsFinal = final,
            AutoAction = action == null ? null : new EnhanceAutoActionDto { Type = action, Sale = new SellResponseDto() },
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
        };
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), before, after);
        return new EnhancePresentationPlan(result, diff, 0, requestId: "same");
    }

    private static void Raise(object target, string name, params object[] arguments)
    {
        var handler = (Delegate)target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        handler.DynamicInvoke(arguments);
    }
}
