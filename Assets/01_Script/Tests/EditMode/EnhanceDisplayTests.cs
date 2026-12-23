using System;
using NUnit.Framework;

public class EnhanceDisplayTests
{
    [TestCase(10000L, false, false, 1L)]
    [TestCase(10001L, false, false, null)]
    [TestCase(null, false, false, null)]
    [TestCase(0L, true, true, null)]
    [TestCase(0L, true, false, null)]
    public void ShortageUsesExactBalanceAndServerDecision(long? gold, bool affordable, bool free, long? expected)
    {
        var data = new EnhanceStateDto
        {
            Preview = new EnhancePreviewDto { Cost = 10001, IsAffordable = affordable, IsFree = free }
        };
        var display = new EnhanceDisplay(EnhanceState.Idle, data, null, gold);
        Assert.AreEqual(expected, display.MissingGold);
        Assert.AreEqual(affordable, data.Preview.IsAffordable);
    }

    [Test]
    public void FinalPanelOnlyBindsMatchingPausedEquipment()
    {
        var first = Guid.NewGuid();
        var next = Guid.NewGuid();
        var data = new EnhanceStateDto
        {
            PausedEquipmentId = first,
            Preview = new EnhancePreviewDto { EquipmentId = first, IsFinal = true }
        };
        EnhanceDisplay Show() => new(EnhanceState.TargetReached, data, null);
        Assert.AreEqual(first, Show().FinalEquipmentId);
        data.PausedEquipmentId = next;
        Assert.IsNull(Show().FinalEquipmentId);
        data.Preview.EquipmentId = next;
        Assert.AreEqual(next, Show().FinalEquipmentId);
        Assert.IsNull(new EnhanceDisplay(EnhanceState.Requesting, data, null).FinalEquipmentId);
        data.Preview = null;
        Assert.IsNull(Show().FinalEquipmentId);
    }

    [Test]
    public void ExpiredPreviewKeepsComboAndOnlyEnabledTarget()
    {
        var preview = new EnhancePreviewDto
        {
            Probabilities = new EnhanceRatesDto { Success = 0.8m },
            Steps = Array.Empty<EnhanceStepDto>(),
            WithoutTimed = new EnhanceOddsDto
            {
                Probabilities = new EnhanceRatesDto { Success = 0.6125m, GreatSuccess = 0.05m },
                Steps = Array.Empty<EnhanceStepDto>()
            }
        };
        var data = new EnhanceStateDto { Combo = 7, TargetLevel = 40, Preview = preview };
        EnhanceDisplay Show(bool expired) => new(EnhanceState.Idle, data, new ProbabilityBreakdown(preview, expired));
        Assert.IsNull(Show(false).TargetLevel);
        Assert.AreEqual(80m, Show(false).Breakdown.Final.Success);
        data.IsTargetEnabled = true;
        var display = Show(true);
        Assert.AreEqual(40, display.TargetLevel);
        Assert.AreEqual(7, display.Combo);
        Assert.AreEqual(61.3m, display.Breakdown.Final.Success);
        Assert.AreEqual(5m, display.Breakdown.Final.GreatSuccess);
    }
}
