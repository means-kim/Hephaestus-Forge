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
    public void ExhaustedAndUnchargedRelicsExplainWhyTheyCannotTrigger()
    {
        var shield = new UserRelicDto { MaxUses = 5, ConsumedUses = 7 };
        Assert.That(RelicText.Current(shield), Does.Contain("0/5 (횟수 소진)"));
        shield.MaxUses = 9;
        Assert.That(RelicText.Current(shield), Does.Contain("2/9").And.Not.Contain("소진"));
        var heart = new UserRelicDto { MaxCharges = 3 };
        Assert.That(RelicText.Current(heart), Does.Contain("0/3 (충전 필요)"));
        heart.CurrentCharges = 1;
        Assert.That(RelicText.Current(heart), Does.Contain("1/3").And.Not.Contain("충전 필요"));
    }

    [Test]
    [SetCulture("ko-KR")]
    public void MoveShowsRemainingUsesAndChargeCapByRelicName()
    {
        var shield = new UserRelicDto { RelicId = "R11", MaxUses = 9, ConsumedUses = 2, Multiplier = 1.75m };
        var heart = new UserRelicDto
        {
            RelicId = "R18",
            SlotIndex = 2,
            MaxCharges = 5,
            CurrentCharges = 4,
            Interval = 3,
            TriggerProgress = 2,
            Multiplier = 1.75m
        };
        var nextShield = shield.AtSlot(2);
        nextShield.MaxUses = 5;
        nextShield.Multiplier = 1m;
        var nextHeart = heart.AtSlot(0);
        nextHeart.MaxCharges = 3;
        nextHeart.CurrentCharges = 3;
        nextHeart.Interval = 5;
        nextHeart.Multiplier = 1m;
        var move = new RelicMovePreview
        {
            Before = new RelicStatSummary(new[] { shield, heart }),
            After = new RelicStatSummary(new[] { nextHeart, nextShield })
        };
        string text = RelicText.Preview(move, id => id == "R11" ? "아테나의 방패" : "헤파이스토스의 심장");
        Assert.That(text, Does.Contain("아테나의 방패  ×1.75 → ×1").And.Contain("남은 횟수 7/9 → 3/5"));
        Assert.That(text, Does.Contain("충전 4/5 → 3/3").And.Contain("주기 3 → 5회"));
        Assert.That(RelicText.Current(heart), Does.Contain("공명의 수정 적용 중 ×1.75").And.Contain("주기 진행 2/3"));
    }

    [Test]
    [SetCulture("ko-KR")]
    public void StatsDistinguishAmplifiedDiscountFromCostIncrease()
    {
        var stats = new RelicStatSummary(new UserRelicDto[0]);
        stats.Add("success_rate", 0.0875m);
        stats.Add("cost_reduction", 0.2625m);
        Assert.That(RelicText.Stats(stats), Does.Contain("성공 +8.75%p").And.Contain("비용 ×0.7375"));
        stats.Add("cost_increase", 0.7875m);
        stats.Add("sale_bonus", 0.25m);
        stats.Add("sale_bonus", 0.75m);
        stats.Add("extra_ether", 2);
        string text = RelicText.Stats(stats);
        Assert.That(text, Does.Contain("비용 ×1.31828125").And.Contain("비용 감소 26.25%").And.Contain("비용 증가 78.75%"));
        Assert.That(text, Does.Contain("판매 ×2.1875").And.Contain("추가 에테르 2개"));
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
