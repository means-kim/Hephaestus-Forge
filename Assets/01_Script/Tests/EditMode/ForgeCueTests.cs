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

    // 재전송은 한 번, 최종 도전은 세지 않는다.
    [TestCase(false, 1)]
    [TestCase(true, 0)]
    public void StrikeIsReportedOncePerRequest(bool final, int expected)
    {
        var effects = new PlayEnhanceEffectUseCase(null, null, null, null, null, null);
        var cues = new WatchForgeCueUseCase(effects, new EquipmentManager(EquipmentTestData.CreateMasterData()));
        int struck = 0;
        cues.Struck += () => struck++;
        for (int i = 0; i < 2; i++)
        {
            Raise(effects, nameof(PlayEnhanceEffectUseCase.ResultRequested), CreatePlan(5, 6, null, final));
        }
        Assert.AreEqual(expected, struck);
    }

    [Test]
    public void BellowsSoundsEveryEighthStrike()
    {
        var clock = CreateClock(1, 0);
        for (int i = 1; i <= 24; i++)
        {
            Assert.AreEqual(i % 8 == 0, clock.Strike(), i.ToString());
            clock.Advance(0.25f);
        }
    }

    [Test]
    public void CoolSoundsOnceAfterComboStops()
    {
        var clock = CreateClock(4, 1);
        clock.Strike();
        clock.Advance(1.25f);
        clock.Strike();
        Assert.AreEqual(ForgeCue.None, clock.Advance(1.25f));
        Assert.AreEqual(ForgeCue.Cool, clock.Advance(0.25f));
        Assert.AreEqual(ForgeCue.None, clock.Advance(1.5f));

        // 한 번만 친 뒤에는 울리지 않고, 다음 연타는 처음부터 센다.
        clock.Strike();
        Assert.AreEqual(ForgeCue.None, clock.Advance(1.5f));
        for (int i = 1; i <= 8; i++)
        {
            Assert.AreEqual(i == 8, clock.Strike());
        }
    }

    [TestCase(0f, 5f, 15f)]
    [TestCase(1f, 12f, 30f)]
    public void RandomCuesStayInsideTheirRanges(float random, float ember, float chain)
    {
        var clock = CreateClock(3, random);
        for (float time = 0.25f; time <= 60; time += 0.25f)
        {
            ForgeCue cues = clock.Advance(0.25f);
            Assert.AreEqual(time % ember == 0, (cues & ForgeCue.Ember) != 0, time.ToString());
            Assert.AreEqual(time % chain == 0, (cues & ForgeCue.Chain) != 0, time.ToString());
        }
    }

    // 장작은 화덕 장면(1~3), 나머지는 대장간 1~7단계에서만 울린다.
    [TestCase(0, false, false)]
    [TestCase(3, true, true)]
    [TestCase(4, false, true)]
    [TestCase(7, false, true)]
    [TestCase(8, false, false)]
    public void CuesFollowForgeStage(int stage, bool hasEmber, bool isActive)
    {
        var clock = CreateClock(stage, 0);
        bool bellows = false;
        for (int i = 0; i < 8; i++)
        {
            bellows |= clock.Strike();
        }
        ForgeCue cues = clock.Advance(15);
        Assert.AreEqual(isActive, bellows);
        Assert.AreEqual(isActive, (cues & ForgeCue.Cool) != 0);
        Assert.AreEqual(isActive, (cues & ForgeCue.Chain) != 0);
        Assert.AreEqual(hasEmber, (cues & ForgeCue.Ember) != 0);
    }

    [Test]
    public void StageChangeStartsOverAndSameStageKeepsTime()
    {
        var clock = CreateClock(1, 0);
        for (int i = 0; i < 7; i++)
        {
            clock.Strike();
        }
        clock.Advance(1);
        clock.Enter(1);
        Assert.AreEqual(ForgeCue.Ember | ForgeCue.Cool, clock.Advance(4));

        for (int i = 0; i < 7; i++)
        {
            clock.Strike();
        }
        clock.Advance(1);
        clock.Enter(2);
        Assert.IsFalse(clock.Strike());
        Assert.AreEqual(ForgeCue.None, clock.Advance(4.5f));
        Assert.AreEqual(ForgeCue.Ember, clock.Advance(0.5f));
    }

    private static ForgeCueClock CreateClock(int stage, float random)
    {
        var clock = new ForgeCueClock(new ForgeCueTiming(), () => random);
        clock.Enter(stage);
        return clock;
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
