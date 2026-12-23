using System.Linq;
using System.Text.Json;
using NUnit.Framework;

public class ComboVersionTests
{
    [Test]
    public void RunKeepsItsOwnThresholdsAcrossVersionChanges()
    {
        var old = Rules("old", 0, 3, 5, 7, 10);
        var current = Rules("current", 0, 1, 5, 10, 20, 30, 50);
        int[] counts = { 0, 1, 4, 5, 9, 10, 19, 20, 29, 30, 49, 50, 51 };
        int[] expected = { 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6 };
        Assert.AreEqual(0, ComboTier.Get(ComboTier.Read(old), 1));
        var tiers = ComboTier.Read(current);
        for (int i = 0; i < counts.Length; i++)
        {
            Assert.AreEqual(expected[i], ComboTier.Get(tiers, counts[i]));
        }

        Assert.AreEqual(4, ComboTier.Get(ComboTier.Read(old), 50));
        Assert.AreEqual(1, ComboTier.Get(ComboTier.Read(old), 3));
    }

    [Test]
    public void OnlyArrivalPlaysAndRetainedComboDoesNotBreak()
    {
        Assert.AreEqual(6, ComboTier.Entry(2, 6, true));
        Assert.AreEqual(0, ComboTier.Entry(6, 6, true));
        Assert.AreEqual(0, ComboTier.Entry(6, 3, false));
        Assert.AreEqual(0, ComboTier.Entry(0, 1, false));
        Assert.IsFalse(ComboTier.Breaks(50, 10));
        Assert.IsFalse(ComboTier.Breaks(0, 0));
        Assert.IsTrue(ComboTier.Breaks(1, 0));
    }

    [TestCase(0, 1, 1)]
    [TestCase(0, 5, 2)]
    [TestCase(4, 10, 3)]
    [TestCase(9, 20, 4)]
    [TestCase(19, 30, 5)]
    [TestCase(29, 50, 6)]
    [TestCase(50, 51, 0)]
    public void 성공은_건너뛴_구간을_제외하고_도착한_구간만_강조한다(int before, int after, int entry)
    {
        var plan = Plan("success", before, after);
        Assert.AreEqual(entry, plan.EntryTier);
        Assert.IsFalse(plan.BreakCombo);
    }

    [Test]
    public void 영원의_망치질_잔여는_파쇄나_성공_강조_없이_표시한다()
    {
        var retained = Plan("failure", 50, 25);
        Assert.AreEqual(4, retained.ComboTier);
        Assert.AreEqual(0, retained.ComboEffectTier);
        Assert.AreEqual(0, retained.EntryTier);
        Assert.IsFalse(retained.BreakCombo);
        CollectionAssert.AreEqual(new[] { "S06" }, retained.TriggeredSynergyIds);
    }

    private static EnhancePresentationPlan Plan(string outcome, int before, int after)
    {
        var tiers = ComboTier.Read(Rules("current", 0, 1, 5, 10, 20, 30, 50));
        var result = new EnhanceResultDto
        {
            InitialResult = outcome,
            PreviousCombo = before,
            NewCombo = after,
            Special = new EnhanceSpecialDto { Boundaries = System.Array.Empty<int>() },
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = System.Array.Empty<int>() }
        };
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), 15, outcome == "success" ? 16 : 15);
        return new EnhancePresentationPlan(result, diff, ComboTier.Get(tiers, after), ComboTier.Get(tiers, before));
    }

    private static BalanceRuleSet Rules(string version, params int[] counts)
    {
        return new BalanceRuleSet(version, counts.Select((count, tier) => new BalanceRuleDto
        {
            SystemType = EnhanceConfigDto.SystemType,
            ContentId = EnhanceComboTierDto.ContentId,
            RuleLevel = tier,
            RuleData = JsonSerializer.SerializeToElement(new { min_combo = count, tier })
        }).Reverse());
    }
}
