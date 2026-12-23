using System.Collections.Generic;
using System.Text.Json;
using NUnit.Framework;

// 서버 응답이 재화 상태와 알림으로 바뀌는지 확인한다.
public class CurrencyManagerTests
{
    private const string Config = @"{""initial_gold"":1000,""initial_ether"":0,""max_gold"":99999999999,""max_ether"":999,
        ""gold_warning_multiplier"":5,""display_decimal_places"":2,""notice_duration"":1.5,""is_placeholder"":true}";

    private CurrencyManager _manager;
    private ShowCurrencyChangesUseCase _showChanges;
    private List<CurrencyNotice> _notices;
    private List<CurrencyType> _resolved;

    [SetUp]
    public void SetUp()
    {
        var masterDataManager = new MasterDataManager(null, null, null);
        var rule = new BalanceRuleDto
        {
            SystemType = CurrencyConfigDto.SystemType,
            ContentId = CurrencyConfigDto.ContentId,
            RuleData = Parse(Config)
        };
        // 서버 없이 기획 데이터를 넣는다.
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(masterDataManager, new object[] { new BalanceRuleSet("test", new[] { rule }) });
        _manager = new CurrencyManager(masterDataManager);
        _showChanges = new ShowCurrencyChangesUseCase(_manager);
        _notices = new List<CurrencyNotice>();
        _resolved = new List<CurrencyType>();
        _showChanges.NoticeRequested += _notices.Add;
        _showChanges.ShortageResolved += _resolved.Add;
    }

    [Test]
    public void ApplyStateChanges_잔액과_통계를_덮어쓴다()
    {
        Apply(4_950, 8);

        Assert.That(_manager.Balance.Gold, Is.EqualTo(4_950));
        Assert.That(_manager.Balance.Ether, Is.EqualTo(8));
        Assert.That(_manager.Balance.InitialGold, Is.EqualTo(1_000));
        Assert.That(_manager.RunStatistics.GoldEarned, Is.EqualTo(5_050));
        Assert.That(_manager.RunStatistics.EtherSpent, Is.EqualTo(2));
        Assert.That(_manager.LifetimeStatistics.GoldEarned, Is.EqualTo(long.MaxValue));
    }

    [Test]
    public void ApplyStateChanges_재화가_없는_응답은_무시한다()
    {
        Apply(100, 0);
        _manager.ApplyStateChanges(Parse("{}"));

        Assert.That(_manager.Balance.Gold, Is.EqualTo(100));
    }

    [Test]
    public void GetCurrencyDisplay_강화_비용이_바뀌면_상태를_다시_알린다()
    {
        var display = new GetCurrencyDisplayUseCase(_manager);
        var states = new List<GoldState>();
        display.Changed += value => states.Add(value.GoldState);

        _manager.SetEnhanceCost(100, false);
        Apply(99, 0);
        _manager.SetEnhanceCost(100, true);
        _manager.SetEnhanceCost(20, false);

        Assert.That(states, Is.EqualTo(new[] { GoldState.Insufficient, GoldState.Free, GoldState.Warning }));
    }

    [Test]
    public void Shortage_해소될_때만_부족_알림을_지운다()
    {
        _manager.SetEnhanceCost(100, false);
        _showChanges.NotifyShortage(CurrencyType.Ether, 3);
        Apply(99, 2);
        Assert.That(_resolved, Is.Empty);

        Apply(100, 3);
        Assert.That(_resolved, Is.EqualTo(new[] { CurrencyType.Gold, CurrencyType.Ether }));
    }

    [Test]
    public void Execute_사라진_양과_소비를_알린다()
    {
        Apply(0, 999);
        int spentCount = 0;
        _showChanges.GoldSpent += () => spentCount++;

        _showChanges.Execute(
            Change("gold", "enhancement_cost", 100, 0, 1_000, 900),
            Change("gold", "great_success_refund", 30, 0, 900, 930),
            Change("ether", "auto_sale", 3, 2, 998, 999),
            Change("ether", "equipment_sale", 0, 0, 999, 999));

        Assert.That(spentCount, Is.EqualTo(1));
        Assert.That(_notices.Count, Is.EqualTo(1));
        Assert.That(_notices[0].Type, Is.EqualTo(CurrencyNoticeType.EtherOverflow));
        Assert.That(_notices[0].LostAmount, Is.EqualTo(2));
    }

    [Test]
    public void 재화_연출은_복원과_실수령_없는_변동을_제외한다()
    {
        var motions = new List<CurrencyChange>();
        _showChanges.MotionRequested += motions.Add;
        Apply(930, 999);
        _showChanges.Execute(
            Change("gold", "enhancement_cost", 100, 0, 1000, 900),
            Change("gold", "great_success_refund", 30, 0, 900, 930),
            Change("ether", "bulk_sale", 3, 2, 998, 999),
            Change("ether", "equipment_sale", 3, 3, 999, 999),
            Change("gold", "equipment_sale", 0, 0, 930, 930));
        Apply(930, 999);

        Assert.AreEqual(3, motions.Count);
        Assert.AreEqual(900, motions[0].Current);
        Assert.AreEqual(930, motions[1].Current);
        Assert.AreEqual(1, motions[2].Actual);
        Assert.AreEqual(999, motions[2].Current);
    }

    private void Apply(long gold, int ether)
    {
        _manager.ApplyStateChanges(Parse($@"{{""currency"":{{""gold"":{gold},""ether"":{ether},""run_initial_gold"":1000,""run_initial_ether"":0,
            ""run_stats"":{{""gold_earned"":5050,""gold_spent"":100,""ether_earned"":10,""ether_spent"":2,""sale_ether_earned"":3}},
            ""lifetime_stats"":{{""gold_earned"":9223372036854775807,""gold_spent"":1,""ether_earned"":1,""ether_spent"":1}}}}}}"));
    }

    private static CurrencyChangeDto Change(
        string currency, string reason, long requested, long overflow, long previous, long current)
    {
        return new CurrencyChangeDto
        {
            Currency = currency,
            Reason = reason,
            Requested = requested,
            Actual = requested - overflow,
            Overflow = overflow,
            Previous = previous,
            Current = current
        };
    }

    private static JsonElement Parse(string json)
    {
        return JsonDocument.Parse(json).RootElement;
    }
}
