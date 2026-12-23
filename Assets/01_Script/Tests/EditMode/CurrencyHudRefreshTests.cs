using System.Reflection;
using System.Text.Json;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class CurrencyHudRefreshTests
{
    private GameObject _hud;
    private CurrencyManager _manager;
    private GetCurrencyDisplayUseCase _display;
    private ShowCurrencyChangesUseCase _changes;

    [SetUp]
    public void SetUp()
    {
        var master = new MasterDataManager(null, null, null);
        var rule = new BalanceRuleDto
        {
            SystemType = CurrencyConfigDto.SystemType,
            ContentId = CurrencyConfigDto.ContentId,
            RuleData = JsonSerializer.Deserialize<JsonElement>(
                @"{""max_gold"":99999999999,""max_ether"":999,""gold_warning_multiplier"":5,""notice_duration"":1.5}")
        };
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(master, new BalanceRuleSet("test", new[] { rule }));
        _manager = new CurrencyManager(master);
        _display = new GetCurrencyDisplayUseCase(_manager);
        _changes = new ShowCurrencyChangesUseCase(_manager);
        _hud = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Currency/CurrencyHud.prefab"));
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_hud);

    [Test]
    public void SameBalanceDoesNotRestartCountAndSpendingIsImmediate()
    {
        var counter = new GoldDisplayCounter(1);
        counter.Snap(100);
        counter.SetBalance(500);
        counter.Tick(0.5f);
        Assert.AreEqual(300, counter.Shown);
        counter.SetBalance(500);
        counter.Tick(0.5f);
        Assert.AreEqual(500, counter.Shown);
        counter.SetBalance(900);
        counter.Tick(0.25f);
        counter.SetBalance(1100);
        Assert.AreEqual(600, counter.Shown);
        counter.SetBalance(1000);
        Assert.AreEqual(1000, counter.Shown);
        Assert.IsFalse(counter.IsCounting);
    }

    [Test]
    public void HiddenBalancesStayHiddenAndResumeAtLatestValues()
    {
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        gold.Initialize(_display, _changes);
        ether.Initialize(_display);
        Apply(100, 2);
        Assert.AreEqual("100 G", Text(gold, "_goldText"));
        Assert.AreEqual("2", Text(ether, "_etherText"));
        Apply(500, 3);
        Assert.AreEqual("100 G", Text(gold, "_goldText"));
        gold.gameObject.SetActive(false);
        ether.gameObject.SetActive(false);
        Apply(390, 4);
        Apply(420, 6);
        Assert.IsFalse(gold.gameObject.activeSelf);
        Assert.IsFalse(ether.gameObject.activeSelf);
        gold.gameObject.SetActive(true);
        ether.gameObject.SetActive(true);
        Lifecycle(gold, "OnEnable");
        Lifecycle(ether, "OnEnable");
        Assert.AreEqual("420 G", Text(gold, "_goldText"));
        Assert.AreEqual("6", Text(ether, "_etherText"));
        _manager.SetEnhanceCost(500, false);
        var warning = (GameObject)Reference(gold, "_warningIcon");
        Assert.IsTrue(warning.activeSelf);
        _manager.SetEnhanceCost(500, true);
        Assert.IsFalse(warning.activeSelf);
    }

    [Test]
    public void RebindingOnlySpendEventsKeepsBalanceWarningAndCurrentCount()
    {
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        gold.Initialize(_display, _changes);
        _manager.SetEnhanceCost(500, false);
        Apply(100, 0);
        Apply(400, 0);
        var next = new ShowCurrencyChangesUseCase(_manager);
        gold.Initialize(_display, next);
        gold.Initialize(_display, next);
        Assert.AreEqual("100 G", Text(gold, "_goldText"));
        Assert.IsTrue(((GameObject)Reference(gold, "_warningIcon")).activeSelf);

        var spend = new CurrencyChangeDto
        {
            Currency = "gold",
            Reason = "enhancement_cost",
            Previous = 400,
            Current = 390,
            Requested = 10,
            Actual = 10
        };
        Apply(390, 0);
        Assert.AreEqual("390 G", Text(gold, "_goldText"));
        var bounce = typeof(GoldView).GetField("_bounceRemaining", BindingFlags.Instance | BindingFlags.NonPublic);
        _changes.Execute(spend);
        Assert.AreEqual(0f, bounce.GetValue(gold));
        next.Execute(spend);
        Assert.That((float)bounce.GetValue(gold), Is.GreaterThan(0f));
    }

    [Test]
    public void NoticesResetOnDisableAndIgnorePreviousSourceAfterRebind()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        view.Initialize(_changes);
        view.Initialize(_changes);
        _manager.SetEnhanceCost(100, false);
        Apply(50, 1);
        _changes.NotifyShortage(CurrencyType.Gold, 100);
        _changes.NotifyShortage(CurrencyType.Gold, 100);
        _changes.NotifyShortage(CurrencyType.Ether, 5);
        Assert.AreEqual("골드가 부족합니다.\n에테르가 부족합니다.", Text(view, "_noticeText"));
        _manager.SetEnhanceCost(100, true);
        Assert.AreEqual("에테르가 부족합니다.", Text(view, "_noticeText"));
        Lifecycle(view, "OnDisable");
        _changes.NotifyShortage(CurrencyType.Ether, 6);
        Lifecycle(view, "OnEnable");
        Assert.IsEmpty(Text(view, "_noticeText"));
        var next = new ShowCurrencyChangesUseCase(_manager);
        view.Initialize(next);
        _changes.NotifyShortage(CurrencyType.Gold, 100);
        Assert.IsEmpty(Text(view, "_noticeText"));
        next.NotifyShortage(CurrencyType.Ether, 3);
        Assert.AreEqual("에테르가 부족합니다.", Text(view, "_noticeText"));
        Apply(50, 3);
        Assert.IsEmpty(Text(view, "_noticeText"));
    }

    [Test]
    public void OverflowUsesLatestExactLossAndDistinguishesReachingLimit()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        view.Initialize(_changes);
        var change = new CurrencyChangeDto
        {
            Currency = "gold",
            Reason = "equipment_sale",
            Requested = 1,
            Previous = 99999999998,
            Current = 99999999999,
            Actual = 1
        };
        _changes.Execute(change);
        Assert.AreEqual("골드 최대 보유량에 도달했습니다.", Text(view, "_noticeText"));
        change.Previous = change.Current;
        change.Actual = 0;
        change.Requested = change.Overflow = 10001;
        _changes.Execute(change);
        change.Requested = change.Overflow = 10002;
        _changes.Execute(change);
        Assert.AreEqual("초과된 10,002 G가 소멸했습니다.", Text(view, "_noticeText"));
    }

    [TestCase("_icon")]
    [TestCase("_warningIcon")]
    [TestCase("_goldText")]
    [TestCase("_etherText")]
    [TestCase("_noticeText")]
    public void MissingReferenceDoesNotInterruptOtherBalanceUpdates(string field)
    {
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        var notice = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        Component owner = field == "_etherText" ? ether : field == "_noticeText" ? notice : gold;
        var serialized = new SerializedObject(owner);
        serialized.FindProperty(field).objectReferenceValue = null;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        Lifecycle(gold, "Awake");
        gold.Initialize(_display, _changes);
        ether.Initialize(_display);
        notice.Initialize(_changes);
        Apply(99999999999, 999);
        _changes.NotifyShortage(CurrencyType.Ether, 1000);
        Lifecycle(gold, "OnDisable");
        Lifecycle(notice, "OnDisable");
        if (field != "_goldText")
        {
            Assert.AreEqual("999.99억 G", Text(gold, "_goldText"));
        }
        if (field != "_etherText")
        {
            Assert.AreEqual("999", Text(ether, "_etherText"));
        }
    }

    private void Apply(long gold, int ether)
    {
        _manager.ApplySnapshot(new CurrencySnapshotDto
        {
            Gold = gold,
            Ether = ether,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
    }

    // EditMode에서는 일반 MonoBehaviour의 활성화 콜백을 직접 호출한다.
    private static void Lifecycle(Component view, string method)
    {
        view.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
    }

    private static Object Reference(Component view, string field)
    {
        return new SerializedObject(view).FindProperty(field).objectReferenceValue;
    }

    private static string Text(Component view, string field)
    {
        return new SerializedObject(Reference(view, field)).FindProperty("m_text").stringValue;
    }
}
