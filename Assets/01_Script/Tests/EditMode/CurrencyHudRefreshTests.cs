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

    [TestCase("gold", "great_success_refund", 30, 130, true)]
    [TestCase("gold", "relic_effect", 1, 101, true)]
    [TestCase("gold", "synergy_effect", 1, 101, true)]
    [TestCase("gold", "equipment_sale", 30, 130, false)]
    [TestCase("gold", "auto_sale", 30, 130, false)]
    [TestCase("gold", "bulk_sale", 30, 130, false)]
    [TestCase("gold", "enhancement_cost", 30, 70, false)]
    [TestCase("gold", "great_success_refund", 0, 100, false)]
    [TestCase("gold", "great_success_refund", 30, 100, false)]
    [TestCase("gold", "great_success_refund", 0, 130, false)]
    [TestCase("ether", "relic_refund", 1, 101, false)]
    public void GoldSoundRequiresActualNonSaleGain(string currency, string reason, int actual, int current, bool expected)
    {
        var change = new CurrencyChange(new CurrencyChangeDto
        {
            Currency = currency,
            Reason = reason,
            Previous = 100,
            Current = current,
            Requested = 30,
            Actual = actual
        });
        Assert.AreEqual(expected, CurrencyNoticeView.IsNonSaleGoldGain(change));
    }

    [Test]
    public void UnassignedGoldSoundDoesNotBlockMotion()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        using var serialized = new SerializedObject(view);
        serialized.FindProperty("_goldGainSound").objectReferenceValue = null;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        view.Initialize(_changes);
        Apply(130, 0);
        _changes.Execute(new CurrencyChangeDto
        {
            Currency = "gold",
            Reason = "great_success_refund",
            Previous = 100,
            Current = 130,
            Requested = 30,
            Actual = 30
        });
        Assert.AreEqual("+30", view.transform.Find("Change").GetComponent<TMPro.TMP_Text>().text);
    }

    // CUR-TC-47~51. 같은 잔액에서 비용과 무료 여부만 바꿔 아이콘과 글자색을 함께 확인한다.
    [Test]
    public void CostChangesRepaintWarningWithoutBalanceChanges()
    {
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        gold.Initialize(_display, _changes);
        Apply(500, 0);
        var warning = (GameObject)Reference(gold, "_warningIcon");
        var label = Reference(gold, "_goldText");
        void Check(int cost, bool free, bool visible, string color)
        {
            _manager.SetEnhanceCost(cost, free);
            Assert.AreEqual(visible, warning.activeSelf);
            var expected = new SerializedObject(gold).FindProperty(color).colorValue;
            Assert.AreEqual((Color32)expected, (Color32)(Color)label.GetType().GetProperty("color").GetValue(label));
            Assert.AreEqual("500 G", Text(gold, "_goldText"));
        }

        Check(101, false, true, "_warningColor");
        Check(100, false, false, "_normalColor");
        Check(501, false, true, "_insufficientColor");
        Check(501, true, false, "_normalColor");
        Check(501, false, true, "_insufficientColor");
    }

    // CUR-TC-33, 53. 잔액과 실제로 사라진 양은 서로 다른 표시다.
    [Test]
    public void EtherAtCapUpdatesImmediatelyAndShowsOnlySixLost()
    {
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        var notice = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        ether.Initialize(_display);
        notice.Initialize(_changes);
        Apply(0, 995);
        Assert.AreEqual("995", Text(ether, "_etherText"));
        Apply(0, 999);
        _changes.Execute(new CurrencyChangeDto
        {
            Currency = "ether",
            Reason = "equipment_sale",
            Previous = 995,
            Current = 999,
            Requested = 10,
            Actual = 4,
            Overflow = 6
        });
        Assert.AreEqual("999", Text(ether, "_etherText"));
        Assert.AreEqual("초과된 에테르 6개가 소멸했습니다.", Text(notice, "_noticeText"));
    }

    // CUR-TC-62, 63의 공통 통계 영역. 결과 화면 진입은 별도로 확인한다.
    [Test]
    public void ResultColumnsKeepRunAndLifetimeTotalsSeparate()
    {
        var view = _hud.AddComponent<CurrencyResultStatsView>();
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        var serialized = new SerializedObject(view);
        serialized.FindProperty("_runText").objectReferenceValue = Reference(gold, "_goldText");
        serialized.FindProperty("_lifetimeText").objectReferenceValue = Reference(ether, "_etherText");
        serialized.ApplyModifiedPropertiesWithoutUndo();
        view.Initialize(new GetRunCurrencyStatisticsUseCase(_manager));
        _manager.ApplySnapshot(new CurrencySnapshotDto
        {
            RunStats = new CurrencyRunStatsDto { GoldEarned = 9999, GoldSpent = 0, EtherEarned = 4, EtherSpent = 1 },
            LifetimeStats = new CurrencyLifetimeStatsDto
            {
                GoldEarned = 100000000,
                GoldSpent = 10000,
                EtherEarned = 12345,
                EtherSpent = 2345
            }
        });
        view.Show();
        Assert.AreEqual("9,999 G\n0 G\n4\n1", Text(view, "_runText"));
        Assert.AreEqual("1.00억 G\n1.00만 G\n12,345\n2,345", Text(view, "_lifetimeText"));
    }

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
    public void BindingAfterSnapshotImmediatelyShowsBalancesAndWarning()
    {
        _manager.SetEnhanceCost(501, false);
        Apply(500, 999);
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        gold.Initialize(_display, _changes);
        ether.Initialize(_display);

        Assert.IsTrue(gold.gameObject.activeSelf);
        Assert.IsTrue(ether.gameObject.activeSelf);
        Assert.AreEqual("500 G", Text(gold, "_goldText"));
        Assert.AreEqual("999", Text(ether, "_etherText"));
        var warning = (GameObject)Reference(gold, "_warningIcon");
        Assert.IsTrue(warning.activeSelf);
        _manager.SetEnhanceCost(501, true);
        Assert.IsFalse(warning.activeSelf);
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
        var backdrop = (UnityEngine.UI.Image)Reference(view, "_noticeBackdrop");
        Assert.IsFalse(backdrop.enabled);
        Assert.IsFalse(backdrop.raycastTarget);
        Assert.Less(backdrop.transform.GetSiblingIndex(), view.transform.GetSiblingIndex());
        view.Initialize(_changes);
        view.Initialize(_changes);
        _manager.SetEnhanceCost(100, false);
        Apply(50, 1);
        _changes.NotifyShortage(CurrencyType.Gold, 100);
        _changes.NotifyShortage(CurrencyType.Gold, 100);
        _changes.NotifyShortage(CurrencyType.Ether, 5);
        Assert.AreEqual("골드가 부족합니다.\n에테르가 부족합니다.", Text(view, "_noticeText"));
        Assert.IsTrue(backdrop.enabled);
        float twoLines = backdrop.rectTransform.rect.height;
        _manager.SetEnhanceCost(100, true);
        Assert.AreEqual("에테르가 부족합니다.", Text(view, "_noticeText"));
        Assert.Less(backdrop.rectTransform.rect.height, twoLines);
        Lifecycle(view, "OnDisable");
        Assert.IsFalse(backdrop.enabled);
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

    [Test]
    public void RepeatedRewardsReuseGraphicsAndLeaveLatestBalancesOnDisable()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        var gold = _hud.GetComponentInChildren<GoldView>(true);
        var ether = _hud.GetComponentInChildren<EtherView>(true);
        gold.Initialize(_display, _changes);
        ether.Initialize(_display);
        view.Initialize(_changes);
        Apply(500, 0);
        int initial = view.transform.childCount;
        for (int i = 1; i <= 3; i++)
        {
            Apply(500, i);
            _changes.Execute(new CurrencyChangeDto
            {
                Reason = "bulk_sale",
                Currency = "ether",
                Actual = 1,
                Requested = 1,
                Previous = i - 1,
                Current = i
            });
        }
        Assert.AreEqual(initial + 2, view.transform.childCount);
        Assert.AreEqual("+3", view.transform.Find("Change").GetComponent<TMPro.TMP_Text>().text);
        Lifecycle(view, "OnDisable");
        _hud.SetActive(false);
        _hud.SetActive(true);
        Assert.AreEqual("3", Text(ether, "_etherText"));
        Assert.AreEqual("500 G", Text(gold, "_goldText"));
        Assert.IsFalse(view.transform.Find("Reward").GetComponent<UnityEngine.UI.Image>().enabled);
    }

    [Test]
    public void FullOverflowClearsPreviousEtherGainButKeepsLossNotice()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        view.Initialize(_changes);
        _changes.Execute(new CurrencyChangeDto
        {
            Currency = "ether",
            Reason = "equipment_sale",
            Previous = 995,
            Current = 999,
            Requested = 10,
            Actual = 4,
            Overflow = 6
        });
        var amount = view.transform.Find("Change").GetComponent<TMPro.TMP_Text>();
        Assert.AreEqual("+4", amount.text);
        _changes.Execute(new CurrencyChangeDto
        {
            Currency = "ether",
            Reason = "equipment_sale",
            Previous = 999,
            Current = 999,
            Requested = 7,
            Actual = 0,
            Overflow = 7
        });
        Assert.IsEmpty(amount.text);
        Assert.IsFalse(view.transform.Find("Reward").GetComponent<UnityEngine.UI.Image>().enabled);
        StringAssert.Contains("7개", Text(view, "_noticeText"));
    }

    [Test]
    public void FreeSnapshotClearsPaidCostAndRefundButPreviewDoesNot()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        view.Initialize(_changes);
        Apply(930, 0);
        _changes.Execute(
            new CurrencyChangeDto
            {
                Currency = "gold",
                Reason = "enhancement_cost",
                Previous = 1000,
                Current = 900,
                Actual = -100
            },
            new CurrencyChangeDto
            {
                Currency = "gold",
                Reason = "great_success_refund",
                Previous = 900,
                Current = 930,
                Actual = 30
            });
        _manager.SetEnhanceCost(100, true);
        var amounts = System.Array.FindAll(view.GetComponentsInChildren<TMPro.TMP_Text>(true), t => t.name == "Change");
        CollectionAssert.AreEquivalent(new[] { "-100", "+30" }, System.Array.ConvertAll(amounts, t => t.text));
        Apply(930, 0);
        Assert.IsTrue(System.Array.TrueForAll(amounts, t => !t.enabled && t.text == ""));
    }

    [Test]
    public void MissingEtherSpriteSkipsFlightButKeepsActualAmount()
    {
        var view = _hud.GetComponentInChildren<CurrencyNoticeView>(true);
        var icon = (UnityEngine.UI.Image)Reference(view, "_etherIcon");
        icon.sprite = null;
        view.Initialize(_changes);
        _changes.Execute(new CurrencyChangeDto
        {
            Currency = "ether",
            Reason = "equipment_sale",
            Previous = 995,
            Current = 999,
            Requested = 10,
            Actual = 4,
            Overflow = 6
        });
        Assert.IsFalse(view.transform.Find("Reward").GetComponent<UnityEngine.UI.Image>().enabled);
        Assert.AreEqual("+4", view.transform.Find("Change").GetComponent<TMPro.TMP_Text>().text);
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
