using NUnit.Framework;

public class ShopMiniTests
{
    [Test]
    public void OnlyChangedOffersPulseAndOnlyVisibleProductsAreRead()
    {
        var notice = new ShopNotice();
        Assert.IsFalse(notice.Draw(3, true, false));
        Assert.IsTrue(notice.Badge);
        Assert.IsFalse(notice.Pulse);
        Assert.IsTrue(notice.Draw(3, true, true));
        Assert.IsFalse(notice.Badge);
        Assert.IsFalse(notice.Draw(3, true, true));
        Assert.IsFalse(notice.Draw(3, true, false));
        Assert.IsFalse(notice.Badge);
        Assert.IsFalse(notice.Draw(4, true, false));
        Assert.IsTrue(notice.Pulse);
        Assert.IsFalse(notice.Draw(4, true, false));
        Assert.IsFalse(notice.Pulse);
        Assert.IsTrue(notice.Badge);
        Assert.IsFalse(notice.Draw(5, false, false));
        Assert.IsFalse(notice.Badge);
    }

    [TestCase(false, false, true)]
    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    public void MiniSeparatesTooltipFromPriceAndMarksOnlyNewSlots(bool locked, bool sold, bool fresh)
    {
        var card = new ShopCard
        {
            Slot = new ShopSlotDto { IsLocked = locked, IsPurchased = sold, IsNewSlot = true },
            Relic = new RelicDto { Name = "시험 유물", Grade = "legendary", Price = 4, EffectText = "효과" },
            Candidates = sold ? System.Array.Empty<string>() : new[] { "S01" }
        };
        var offer = new ShopMiniOffer(card, new RelicGradeDto { Name = "전설" }, true);
        Assert.AreEqual(fresh, offer.Fresh);
        Assert.AreEqual(sold, offer.Purchased);
        Assert.AreEqual(locked, offer.Locked);
        Assert.AreEqual(!sold, offer.Candidate);
        Assert.AreEqual(!sold, offer.Legendary);
        Assert.AreEqual(sold ? "구매 완료" : "4 에테르", offer.Label);
        StringAssert.Contains("시험 유물", offer.Tooltip);
        StringAssert.Contains("전설", offer.Tooltip);
        Assert.AreEqual(!sold, offer.Tooltip.Contains("S01"));
    }
}
