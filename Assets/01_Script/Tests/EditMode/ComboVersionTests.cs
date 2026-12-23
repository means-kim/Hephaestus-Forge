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
