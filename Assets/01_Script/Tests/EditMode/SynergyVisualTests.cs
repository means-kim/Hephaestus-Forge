using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

public class SynergyVisualTests
{
    private static readonly SynergyConfigDto Config = new SynergyConfigDto
    {
        FirstCompletionDuration = 1.5m,
        CompletedBeforeDuration = 0.5m,
        ReactivationDuration = 0.3m
    };

    [Test]
    public void RebirthStaysInPurchaseCelebrationButNeverUsesTriggerSlots()
    {
        var change = new SynergyChangeDto
        {
            Activated = new[] { new SynergyActivationDto { SynergyId = "S05", Tier = "first_completion" } }
        };
        CollectionAssert.AreEqual(new[] { "S05" }, SynergyDisplay.CelebrationIds(change, new SynergyStatus[0]));
        var ids = new[] { "S05", "S06", "S06", null, "S05", "S02" };
        CollectionAssert.AreEqual(new[] { "S06", "S02" }, SynergyPanelView.TriggerOrder(ids));
    }

    [TestCase("first_completion", 1.5)]
    [TestCase("completed_before", 0.5)]
    [TestCase("reactivated_this_run", 0.3)]
    public void ServerTierSelectsDuration(string tier, double seconds)
    {
        var change = new SynergyChangeDto { Activated = new[] { new SynergyActivationDto { Tier = tier } } };
        Assert.That(SynergyDisplay.Duration(change, Config), Is.EqualTo((decimal)seconds));
    }

    [Test]
    public void DualIncludesAlreadyActiveBadgeAndDoesNotStackDurations()
    {
        var active = new[]
        {
            new SynergyStatus { SynergyId = "S01", IsActive = true },
            new SynergyStatus { SynergyId = "S02" },
            new SynergyStatus { SynergyId = "S03", IsActive = true }
        };
        var first = new SynergyActivationDto { SynergyId = "S03", Tier = "first_completion" };
        var change = new SynergyChangeDto { IsDual = true, Activated = new[] { first } };
        Assert.That(SynergyDisplay.CelebrationIds(change, active), Is.EqualTo(new[] { "S01", "S03" }));
        change.Activated = new[] { first, new SynergyActivationDto { SynergyId = "S01", Tier = "completed_before" } };
        Assert.That(SynergyDisplay.Duration(change, Config), Is.EqualTo(1.5m));
        change.Activated = new SynergyActivationDto[0];
        Assert.That(SynergyDisplay.CelebrationIds(change, active), Is.Empty);
    }

    [Test]
    public void UndiscoveredRowsDoNotExposeComponentsOrEffects()
    {
        var rule = new SynergyDto { RequiredRelicIds = new[] { "R01", "R06", "R07" } };
        var status = new SynergyStatus { EffectText = "효과", Description = "비공개" };
        var owned = new HashSet<string> { "R01" };
        string hidden = SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
        Assert.That(hidden, Is.EqualTo("필요 유물 3개\n힌트"));
        status.Discovery = SynergyDiscoveryState.Completed;
        string text = SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
        Assert.That(text, Does.Contain("R06 (미보유)").And.Contain("효과").And.Not.Contain("비공개"));
    }

    [Test]
    public void CatalogMatchesSynergyIds()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SynergyVisualCatalog>("Assets/07_Data/RelicSynergy/SynergyVisualCatalog.asset");
        for (int i = 1; i <= 6; i++)
        {
            string id = $"S{i:00}";
            Assert.That(catalog.Get(id).name, Does.StartWith(id + "_"));
        }
    }
}
