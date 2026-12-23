using NUnit.Framework;
using UnityEditor;

public class BuffVisualTests
{
    [Test]
    public void 정렬_뒤에는_포인터_아래_칸의_최신_효과만_표시한다()
    {
        var old = new BuffStateDto { SourceId = "B03", RemainingUses = 2 };
        var previous = new[] { old };
        var updated = new BuffStateDto { SourceId = "B03", RemainingUses = 1 };
        var next = new BuffStateDto { SourceId = "B05" };
        Assert.AreSame(updated, BuffDisplayText.RefreshHover(previous, new[] { updated }, old));
        Assert.AreSame(next, BuffDisplayText.RefreshHover(previous, new[] { next, updated }, old));
        Assert.IsNull(BuffDisplayText.RefreshHover(previous, new BuffStateDto[0], old));
        var overflow = new BuffStateDto[BuffDisplayText.Capacity + 1];
        overflow[BuffDisplayText.Capacity] = old;
        Assert.IsNull(BuffDisplayText.RefreshHover(overflow, overflow, old));
    }

    [TestCase(5001, 6, false)]
    [TestCase(5000, 5, true)]
    [TestCase(1, 1, true)]
    [TestCase(0, 0, false)]
    public void CountdownUsesExactTime(double ms, int seconds, bool blink)
    {
        Assert.That(BuffDisplayText.Seconds(ms), Is.EqualTo(seconds));
        Assert.That(BuffDisplayText.Blink(ms, false), Is.EqualTo(blink));
        Assert.That(BuffDisplayText.Blink(ms, true), Is.False);
        Assert.That(BuffDisplayText.Fill(ms, 6250), Is.EqualTo(ms / 6250).Within(0.0001));
    }

    [Test]
    public void InapplicableIsIndependentOfPause()
    {
        var item = new BuffStateDto { DurationMs = 6250, Reason = "FINAL_ENHANCE" };
        string tip = BuffDisplayText.Tooltip(item, "번개", "효과", 4100, false);
        Assert.That(tip, Does.Contain("5초").And.Contain("최종 강화").And.Contain("계속 감소").And.Not.Contain("시간 정지"));
        Assert.That(BuffDisplayText.Tooltip(item, "번개", "효과", 4100, true),
            Does.Contain("시간 정지").And.Not.Contain("계속 감소"));
        item.IsApplicable = true;
        Assert.That(BuffDisplayText.Tooltip(item, "번개", "효과", 4100, false), Does.Not.Contain("계속 감소"));
    }

    [Test]
    public void WarningOnlyListsActualLosses()
    {
        Assert.That(BuffDisplayText.Warning(new string[0]), Is.Empty);
        Assert.That(BuffDisplayText.Warning(new[] { "섭리", "섭리", "신화" }), Is.EqualTo("사라지는 효과  섭리, 신화"));
    }

    [Test]
    public void BuffCatalogHasAllSourcesAndLevels()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BuffVisualCatalog>("Assets/07_Data/Buff/BuffVisualCatalog.asset");
        for (int n = 1; n <= 8; n++)
        {
            Assert.That(catalog.Get($"B{n:00}").name, Does.StartWith($"B{n:00}_"));
        }

        for (int n = 1; n <= 5; n++)
        {
            Assert.That(catalog.Get($"Level{n}").name, Is.EqualTo($"UI15_Buff_{n}"));
        }

        foreach (string id in new[] { "SB01", "SB02", "SB03", "SB04", "R12", "UI03", "UI11" })
        {
            Assert.That(catalog.Get(id), Is.Not.Null, id);
        }
    }
}
