using NUnit.Framework;

public class RelicTextTests
{
    [Test]
    public void CounterUsesRemainingUsesOrCurrentCharges()
    {
        Assert.That(RelicText.Counter(null), Is.Empty);
        Assert.That(RelicText.Counter(new UserRelicDto { MaxUses = 9, ConsumedUses = 2 }), Is.EqualTo("7/9"));
        Assert.That(RelicText.Counter(new UserRelicDto { MaxCharges = 3, CurrentCharges = 1 }), Is.EqualTo("1/3"));
    }

    [Test]
    public void PreviewComparesRelicsAcrossSlotChanges()
    {
        var before = new UserRelicDto { SlotIndex = 0, RelicId = "R11", Multiplier = 1m };
        var after = new UserRelicDto { SlotIndex = 2, RelicId = "R11", Multiplier = 2m };
        var preview = new RelicMovePreview
        {
            Before = new RelicStatSummary(new[] { before }),
            After = new RelicStatSummary(new[] { after })
        };

        Assert.That(RelicText.Preview(preview), Does.Contain("R11  ×1 → ×2"));
        Assert.That(before.SlotIndex, Is.Zero);
    }
}
