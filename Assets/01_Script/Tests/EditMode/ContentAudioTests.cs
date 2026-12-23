using System.Linq;
using NUnit.Framework;

public class ContentAudioTests
{
    [TestCase(0, false, 1f, 0)]
    [TestCase(1, false, 0.8f, 0)]
    [TestCase(1, false, 0.9f, 1)]
    [TestCase(2, false, 0.5f, 1)]
    [TestCase(2, false, 1f, 2)]
    [TestCase(3, false, 0f, 0)]
    [TestCase(3, false, 1f, 1)]
    [TestCase(3, true, 1f, 2)]
    [TestCase(1, true, 1f, 0)]
    public void RevealUsesOnlyNewLegendaryFaces(int legendary, bool locked, float progress, int sounds)
    {
        var slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto
        {
            SlotIndex = i,
            RelicId = $"R{i + 1:00}",
            IsNewSlot = true,
            IsLocked = locked && i == 0
        }).ToArray();
        var relics = slots.Take(legendary).Select(s => new RelicDto { RelicId = s.RelicId, Grade = "legendary" });
        var result = new ShopResponseDto();
        ShopRefreshSummary.CountFresh(result, slots, relics);
        Assert.AreEqual(sounds, ShopEffectView.RevealSoundCount(result, progress));
    }

    [TestCase("store", 0.2f, 0.15f)]
    [TestCase("swap", 0.3f, 0.2f)]
    [TestCase("move", 0.2f, 0.2f)]
    [TestCase("swap", 0.1f, 0.1f)]
    public void ContactFitsExistingMotion(string action, float duration, float expected)
    {
        Assert.AreEqual(expected, StorageSlotBarView.ImpactTime(action, duration));
    }
}
