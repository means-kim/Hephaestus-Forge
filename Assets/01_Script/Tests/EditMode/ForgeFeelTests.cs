using System;
using NUnit.Framework;

public class ForgeFeelTests
{
    [Test]
    public void ImpactUsesAppliedGuaranteeAndProtection()
    {
        var result = new EnhanceResultDto();
        EnhanceImpact Impact(EnhanceResultType type) => EnhanceImpactSelector.Select(type, result);

        Assert.AreEqual(EnhanceImpact.Success, Impact(EnhanceResultType.Success));
        Assert.AreEqual(EnhanceImpact.Slip, Impact(EnhanceResultType.Slip));
        Assert.AreEqual(EnhanceImpact.Failure, Impact(EnhanceResultType.Failure));
        Assert.AreEqual(EnhanceImpact.GreatFailure, Impact(EnhanceResultType.GreatFailure));
        result.IsTutorialAdjusted = true;
        Assert.AreEqual(EnhanceImpact.Guaranteed, Impact(EnhanceResultType.Success));
        result.IsTutorialAdjusted = false;
        var buff = new BuffEventDto { Type = "acquire", BuffId = "B05" };
        result.BuffEvents = new[] { buff };
        Assert.AreEqual(EnhanceImpact.Success, Impact(EnhanceResultType.Success));
        buff.Type = "consume";
        Assert.AreEqual(EnhanceImpact.Guaranteed, Impact(EnhanceResultType.Success));
        Assert.AreEqual(EnhanceImpact.GreatSuccess, Impact(EnhanceResultType.GreatSuccess));
        result.Protection = new EnhanceProtectionDto { Type = "replace_drop" };
        Assert.AreEqual(EnhanceImpact.Protection, Impact(EnhanceResultType.Destruction));
        result.Protection = null;
        result.IsDestroyed = true;
        Assert.AreEqual(EnhanceImpact.Destruction, Impact(EnhanceResultType.Destruction));
    }

    [Test]
    public void AcquisitionSkipCannotBypassDestruction()
    {
        for (int count = 0; count <= 4; count++)
        {
            var normal = new BuffEffectPlan(count, true, false, true, false);
            Assert.IsTrue(normal.VisualEnd >= 0.8f);
            Assert.AreEqual(0.35f + normal.Duration, normal.Total);
            Assert.IsTrue(normal.Total + 0.08f <= 1.5f);
            Assert.IsFalse(normal.CanSkipAt(0));
            Assert.AreEqual(count > 0, normal.CanSkipAt(normal.Start));
            var final = new BuffEffectPlan(count, true, true, true, false);
            Assert.IsFalse(final.CanSkipAt(final.Start));
        }

        var repeat = new BuffEffectPlan(4, true, true, false, true);
        Assert.IsFalse(repeat.CanSkipAt(1.24f));
        Assert.IsTrue(repeat.CanSkipAt(1.25f));
        Assert.IsFalse(new BuffEffectPlan(4, true, false, false, true).CanSkipAt(1));
    }

    [Test]
    public void OnlyFirstArrivalHasGrowthTail()
    {
        float Accent(int index) => EquipmentEvolutionDiff.AccentSeconds(index, new[] { 1, 3, 6, 10, 15 });
        Assert.AreEqual(0.4f, Accent(1));
        Assert.AreEqual(0.5f, Accent(3));
        Assert.AreEqual(0.7f, Accent(6));
        Assert.AreEqual(1f, Accent(10));
        Assert.AreEqual(1.5f, Accent(15));
        Assert.AreEqual(0.3f, EquipmentEvolutionDiff.AccentSeconds(5, new[] { 3, 4, 5 }));
        Assert.AreEqual(0f, EquipmentEvolutionDiff.AccentSeconds(5, Array.Empty<int>()));
    }

    [Test]
    public void SaleUsesReceiptsAndConfirmedSelectionOrder()
    {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        var selected = new[] { (a, 3), (Guid.NewGuid(), 2), (b, 0) };
        var balance = new CurrencyBalance(new CurrencySnapshotDto { Ether = 12 });
        var response = new SellResponseDto
        {
            SaleType = "bulk",
            Sold = new[] { new SoldItemDto { EquipmentId = b }, new SoldItemDto { EquipmentId = a } },
            GoldOverflow = 12,
            TotalEther = 2
        };
        var sale = new SaleSummary(response, balance, selected);
        Assert.AreEqual(2, sale.SoldSlots.Length);
        Assert.AreEqual(3, sale.SoldSlots[0]);
        Assert.AreEqual(0, sale.SoldSlots[1]);
        var tiers = new SaleParticleTiers();
        Assert.AreEqual(0, tiers.Coins(sale.Gold), "초과분만 있는 골드는 표시하지 않는다.");
        Assert.AreEqual(2, tiers.Gems(sale.Ether));
        Assert.AreEqual(12L, sale.Changes[1].Current);
        var repeated = new SaleSummary(response, balance, new[] { (a, 3), (a, 3), (b, 0) });
        Assert.AreEqual(2, repeated.SoldSlots.Length);
        Assert.AreEqual(0, repeated.SoldSlots[1]);
        Assert.AreEqual(0, new SaleSummary(response, balance).SoldSlots.Length);
    }

    [TestCase(0, 0)]
    [TestCase(1, 3)]
    [TestCase(99, 3)]
    [TestCase(100, 5)]
    [TestCase(999, 5)]
    [TestCase(1000, 8)]
    [TestCase(9999, 8)]
    [TestCase(10000, 12)]
    [TestCase(99999, 12)]
    [TestCase(100000, 16)]
    [TestCase(long.MaxValue, 16)]
    public void SaleCoinsFollowReceivedGoldTier(long gold, int expected)
    {
        Assert.AreEqual(expected, new SaleParticleTiers().Coins(gold));
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(2, 2)]
    [TestCase(3, 3)]
    [TestCase(4, 4)]
    [TestCase(5, 4)]
    [TestCase(6, 6)]
    [TestCase(999, 6)]
    public void SaleGemsFollowReceivedEtherTier(int ether, int expected)
    {
        Assert.AreEqual(expected, new SaleParticleTiers().Gems(ether));
    }
}
