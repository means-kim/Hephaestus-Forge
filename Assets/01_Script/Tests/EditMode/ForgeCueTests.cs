using System;
using System.Reflection;
using NUnit.Framework;

public class ForgeCueTests
{
    [Test]
    public void BellowsRepeatWithinStreakAndCoolOnceAfterwards()
    {
        var rhythm = new ForgeStrikeRhythm();
        int bellows = 0;
        for (int i = 0; i < 16; i++)
        {
            bellows += rhythm.Strike() ? 1 : 0;
            Assert.IsFalse(rhythm.Advance(0.2f));
        }
        Assert.AreEqual(2, bellows);
        Assert.IsTrue(rhythm.Advance(1.4f));
        Assert.IsFalse(rhythm.Advance(2));
    }

    [Test]
    public void SeparateStrikesStaySilent()
    {
        var rhythm = new ForgeStrikeRhythm();
        for (int i = 0; i < 20; i++)
        {
            Assert.IsFalse(rhythm.Strike());
            Assert.IsFalse(rhythm.Advance(1.5f));
        }
    }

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
        int struck = 0;
        int quenched = 0;
        cues.Struck += () => struck++;
        cues.Quenched += () => quenched++;
        for (int i = 0; i < 2; i++)
        {
            var plan = CreatePlan(before, after, action, final);
            Raise(effects, nameof(PlayEnhanceEffectUseCase.StrikeRequested), plan);
            Raise(effects, nameof(PlayEnhanceEffectUseCase.ResultRequested), plan);
        }
        Assert.AreEqual(expected, quenched);
        Assert.AreEqual(final ? 0 : 1, struck);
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
