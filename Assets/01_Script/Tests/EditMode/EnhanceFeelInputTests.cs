using System;
using NUnit.Framework;

public class EnhanceFeelInputTests
{
    [TestCase("success", null, GameFeelResult.Success)]
    [TestCase("great_success", null, GameFeelResult.GreatSuccess)]
    [TestCase("failure", null, GameFeelResult.Failure)]
    [TestCase("slip", null, GameFeelResult.Slip)]
    [TestCase("great_failure", null, GameFeelResult.GreatFailure)]
    [TestCase("destroy", null, GameFeelResult.Destroyed)]
    [TestCase("destroy", "full", GameFeelResult.Protected)]
    [TestCase("slip", "drop_nullify", GameFeelResult.Protected)]
    [TestCase("destroy", "replace_drop", GameFeelResult.Replaced)]
    public void 막은_결과는_원래_결과보다_먼저_보여_준다(string type, string protection, GameFeelResult expected)
    {
        EnhanceResultDto result = Result(type, 20, 20);
        result.Protection = protection == null ? null : new EnhanceProtectionDto { Type = protection };

        Assert.That(Create(result, 20).Result, Is.EqualTo(expected));
    }

    [TestCase(10, 11, 10, true)]
    [TestCase(10, 11, 11, false)]
    [TestCase(10, 10, 10, false)]
    public void 회차_최고_단계를_넘을_때만_기록이다(int before, int after, int highest, bool expected)
    {
        GameFeelInput input = Create(Result("success", before, after), highest);

        Assert.That(input.Has(GameFeelEvent.Record), Is.EqualTo(expected));
        Assert.That(input.Highest, Is.EqualTo(Math.Max(after, highest)));
    }

    [TestCase("success", 19, 20, true)]
    [TestCase("failure", 19, 19, false)]
    public void 십단위_도전에_실패하면_성장으로_보지_않는다(string type, int before, int after, bool expected)
    {
        EnhanceResultDto result = Result(type, before, after);
        result.Special.Boundaries = new[] { 20 };

        Assert.That(Create(result, 19).Has(GameFeelEvent.Milestone), Is.EqualTo(expected));
    }

    [TestCase("success", true)]
    [TestCase("great_success", false)]
    public void 확정_성공은_일반_성공일_때만_따로_강조한다(string type, bool expected)
    {
        EnhanceResultDto result = Result(type, 10, 11);
        result.BuffEvents = new[] { new BuffEventDto { Type = "consume", BuffId = "B05" } };

        Assert.That(Create(result, 10).Has(GameFeelEvent.Guaranteed), Is.EqualTo(expected));
    }

    [Test]
    public void 축복은_실제로_파괴되어_버프를_얻었을_때만_온다()
    {
        EnhanceResultDto result = Result("destroy", 20, 20);
        result.BuffEvents = new[] { new BuffEventDto { Type = "acquire" } };
        Assert.That(Create(result, 20).Has(GameFeelEvent.Blessing), Is.False);

        result.IsDestroyed = true;
        Assert.That(Create(result, 20).Has(GameFeelEvent.Blessing), Is.True);
    }

    [Test]
    public void ReplayedResponseDoesNotNotifyAgainAfterResumeOrHideEqualNewHit()
    {
        var version = new RunVersion();
        version.Start("run", 1);
        var feel = new GameFeelUseCase(new GameFeelManager());
        int count = 0;
        feel.Requested += _ => count++;
        feel.BeginRun("run");

        bool Deliver(string requestId, long saveVersion)
        {
            var response = new RpcResponseDto<EnhanceResultDto>
            {
                Success = true,
                RequestId = requestId,
                SaveVersion = saveVersion,
                Result = Result("failure", 20, 20)
            };
            if (!version.TryAdvance("run", response.SaveVersion))
            {
                return false;
            }
            var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 20, 20);
            var plan = new EnhancePresentationPlan(response.Result, diff, 0);
            var input = EnhanceFeelInput.Create(plan, "run", response.RequestId, 20);
            return feel.PlayAsync(input).GetAwaiter().GetResult();
        }

        Assert.IsTrue(Deliver("first", 2));
        Assert.IsFalse(Deliver("first", 2));
        feel.EndRun();
        feel.BeginRun("run");
        Assert.IsFalse(Deliver("first", 3));
        Assert.IsTrue(Deliver("second", 4));
        Assert.AreEqual(2, count);
    }

    private static GameFeelInput Create(EnhanceResultDto result, int highest)
    {
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), result.LevelBefore, result.LevelAfter);
        return EnhanceFeelInput.Create(new EnhancePresentationPlan(result, diff, 0), "run", "hit", highest);
    }

    private static EnhanceResultDto Result(string type, int before, int after)
    {
        return new EnhanceResultDto
        {
            InitialResult = type,
            LevelBefore = before,
            LevelAfter = after,
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
        };
    }
}
