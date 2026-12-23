using NUnit.Framework;

public class EnhanceRepeatTests
{
    private const float Contact = 0.14f;

    [TestCase(0f, false)]
    [TestCase(0.139f, false)]
    [TestCase(Contact, true)]
    [TestCase(0.3f, true)]
    public void 내려오는_망치는_다음_일반_타격이_와도_이어_간다(float swing, bool expected)
    {
        Assert.AreEqual(expected, HammerView.StartsSwing(Hit("second"), Hit("first"), swing));
    }

    [Test]
    public void 같은_요청은_망치를_다시_내려치지_않는다()
    {
        Assert.IsFalse(HammerView.StartsSwing(Hit("first"), Hit("first"), Contact));
        Assert.IsTrue(HammerView.StartsSwing(Hit("first"), null, Contact));
        // 요청 ID가 없는 서로 다른 결과는 같은 요청으로 보지 않는다.
        Assert.IsTrue(HammerView.StartsSwing(Hit(null), Hit(null), Contact));
    }

    [Test]
    public void 최종_타격은_일반_타격에_합치지_않는다()
    {
        Assert.IsTrue(HammerView.StartsSwing(Hit("final", true), Hit("first"), 0));
    }

    [TestCase(1, -1, false)]
    [TestCase(1, 10, true)]
    [TestCase(5, -10, true)]
    [TestCase(99, 1, false)]
    [TestCase(99, -10, true)]
    public void 목표는_범위의_끝에서_더_움직이지_않는다(int level, int amount, bool expected)
    {
        var config = new EnhanceConfigDto { MinTargetLevel = 1, MaxTargetLevel = 99 };
        Assert.AreEqual(expected, TargetLevelRule.CanStep(config, level, amount));
    }

    private static EnhancePresentationPlan Hit(string id, bool isFinal = false)
    {
        var result = new EnhanceResultDto
        {
            InitialResult = "success",
            IsFinal = isFinal,
            LevelBefore = 10,
            LevelAfter = 11,
            Special = new EnhanceSpecialDto { Boundaries = System.Array.Empty<int>() },
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = System.Array.Empty<int>() }
        };
        return new EnhancePresentationPlan(
            result, new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 10, 11), 0, requestId: id);
    }
}
