using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class RelicPanelCasesTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;
    private RelicBarView _bar;
    private SynergyPanelView _panel;

    [SetUp]
    public void SetUp()
    {
        _root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab"));
        _bar = _root.GetComponentInChildren<RelicBarView>(true);
        _panel = _root.GetComponentInChildren<SynergyPanelView>(true);
        Set(_bar, "_status", new RequestStatusManager());
        Set(_bar, "_definition", new Func<string, RelicDto>(id => new RelicDto
        {
            RelicId = id,
            Name = "유물 " + id,
            Grade = id == "R11" ? "rare" : "legendary",
            EffectText = "파괴 방지"
        }));
        Set(_bar, "_grade", new Func<string, RelicGradeDto>(grade => new RelicGradeDto
        {
            Name = grade == "rare" ? "희귀" : "전설",
            ColorHex = grade == "rare" ? "#34D5BF" : "#FFC542"
        }));
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    [Test]
    public void DismissConsumesOnlyTheFirstEscapeWhileManagementIsOpen()
    {
        _bar.Show(new RelicStatSummary(Array.Empty<UserRelicDto>()));
        var closed = 0;
        _bar.PopupChanged += open => closed += open ? 0 : 1;
        Assert.IsFalse(_bar.TryDismissManagement());
        _bar.Open(0);
        Assert.IsTrue(_bar.TryDismissManagement());
        Assert.IsFalse(_bar.IsOpen);
        Assert.IsFalse(_bar.TryDismissManagement());
        Assert.AreEqual(1, closed);
    }

    // REL-TC-68~71. 중간 빈칸이 있어도 마지막 슬롯을 당기지 않는다.
    [Test]
    public void FifthSlotKeepsGradeCounterAndTooltipAfterReplacingConsumableWithCharge()
    {
        var slots = Field<RectTransform>(_bar, "_slots");
        Assert.AreEqual(5, slots.childCount);
        var last = slots.GetChild(4).GetComponent<RelicSlotView>();
        var item = new UserRelicDto { SlotIndex = 4, RelicId = "R11", MaxUses = 5, ConsumedUses = 4, Multiplier = 1m };
        _bar.Show(new RelicStatSummary(new[] { item }));
        Assert.AreEqual("1/5", Text(last, "_counter"));
        Assert.AreEqual(new Color32(52, 213, 191, 255), Tint(last, "_frame"));
        _bar.Hover(4);
        Assert.That(Text(_bar, "_tooltip"), Does.Contain("유물 R11").And.Contain("희귀").And.Contain("남은 횟수 1/5"));
        Assert.That(Text(_bar, "_tooltip"), Does.Contain("보유").And.Contain("[R] 유물 관리"));

        var charged = new UserRelicDto { SlotIndex = 4, RelicId = "R18", MaxCharges = 3, CurrentCharges = 2, Multiplier = 1m };
        _bar.Show(new RelicStatSummary(new[] { charged }));
        Assert.IsFalse(Field<Component>(_bar, "_tooltip").transform.parent.gameObject.activeSelf);
        _bar.Hover(4);
        Assert.AreEqual(new Color32(255, 197, 66, 255), Tint(last, "_frame"));
        Assert.AreEqual("2/3", Text(last, "_counter"));
        Assert.That(Text(_bar, "_tooltip"), Does.Contain("충전 2/3").And.Not.Contain("R11"));
        Assert.AreEqual("—", Text(slots.GetChild(3).GetComponent<RelicSlotView>(), "_label"));
    }

    [TestCase(2, 3)]
    [TestCase(3, 2)]
    [TestCase(1, 0)]
    public void ChargeCounterMatchesDetailAtRevealBeforeCooldown(int before, int after)
    {
        UserRelicDto Heart(int charges) => new()
        {
            SlotIndex = 2,
            RelicId = "R18",
            InstanceId = "heart",
            CurrentCharges = charges,
            MaxCharges = 3
        };
        _bar.Show(new RelicStatSummary(new[] { Heart(before) }));
        _bar.Open(2);
        var confirmed = new RelicStatSummary(new[] { Heart(after) });
        Set(_bar, "_readSummary", new Func<int, UniTask<RelicStatSummary>>(_ => UniTask.FromResult(confirmed)));
        var change = Heart(after);
        change.MaxCharges = null;
        bool defended = before > after;
        var result = new EnhanceResultDto
        {
            IsFinal = defended,
            InitialResult = defended ? "destroy" : "success",
            Protection = defended ? new EnhanceProtectionDto { Type = "full", RelicId = "R18", SlotIndex = 2 } : null,
            Special = new EnhanceSpecialDto { Boundaries = defended ? Array.Empty<int>() : new[] { 10 } },
            Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
            RelicChanges = new RelicActionDto { Changed = new[] { change } }
        };
        int level = defended ? 99 : 9;
        var diff = new EquipmentEvolutionDiff(EquipmentTestData.CreateResolver(), level, defended ? 99 : 10);
        _bar.PlayResult(new EnhancePresentationPlan(result, diff, 0));
        var slot = Field<RectTransform>(_bar, "_slots").GetChild(2).GetComponent<RelicSlotView>();
        Assert.AreEqual($"{after}/3", Text(slot, "_counter"));
        StringAssert.Contains($"충전 {after}/3", Text(_bar, "_detail"));
        StringAssert.Contains($"보호 {after}회", Text(_bar, "_summary"));
        if (after == 0)
        {
            StringAssert.Contains("충전 필요", Text(_bar, "_detail"));
        }
    }

    // 관리창의 큰 칸은 바와 같은 배치를 보여 준다. 연출 레이어는 바의 칸에만 있다.
    [Test]
    public void ManagementSlotsMirrorBarAndEmptySelectionCannotMove()
    {
        var item = new UserRelicDto { SlotIndex = 1, RelicId = "R18", MaxCharges = 3, CurrentCharges = 2, Multiplier = 1m };
        _bar.Show(new RelicStatSummary(new[] { item }));
        var slots = Field<RectTransform>(_bar, "_slots");
        var panel = Field<RectTransform>(_bar, "_panelSlots");
        Assert.AreEqual(slots.childCount, panel.childCount);
        for (int i = 0; i < slots.childCount; i++)
        {
            var small = slots.GetChild(i).GetComponent<RelicSlotView>();
            var large = panel.GetChild(i).GetComponent<RelicSlotView>();
            Assert.IsTrue(small.Effects != null);
            Assert.IsTrue(large.Effects == null);
            Assert.AreEqual(Text(small, "_counter"), Text(large, "_counter"));
            Assert.AreEqual(Tint(small, "_frame"), Tint(large, "_frame"));
        }

        Assert.AreEqual("장착 1/5", Text(_bar, "_equipped"));
        _bar.Open(1);
        Assert.AreEqual("유물 R18", Text(_bar, "_detailName"));
        Assert.IsTrue(Field<Button>(_bar, "_moveButton").interactable);
        _bar.Open(0);
        Assert.AreEqual("빈 슬롯", Text(_bar, "_detailName"));
        Assert.IsFalse(Field<Button>(_bar, "_moveButton").interactable);
    }

    // 등록 전 시너지는 선택한 유물이 구성에 든다는 사실도 드러내지 않는다.
    [Test]
    public void SelectedRelicShowsOnlyRegisteredSynergyAndLinksItsSlots()
    {
        var status = Active("S01");
        _bar.Show(new RelicStatSummary(new[]
        {
            new UserRelicDto { RelicId = "R06", SlotIndex = 0 },
            new UserRelicDto { RelicId = "R07", SlotIndex = 1 },
            new UserRelicDto { RelicId = "R01", SlotIndex = 3 }
        }));
        Refresh(status);
        var focus = Field<SynergyFocusView>(_panel, "_focus");
        bool[] Shown(string field) => System.Linq.Enumerable.ToArray(
            System.Linq.Enumerable.Select(Field<RawImage[]>(focus, field), image => image.enabled));
        _bar.Open(0);
        Assert.AreEqual("이름 S01", Text(focus, "_name"));
        Assert.IsFalse(Field<TMPro.TMP_Text>(focus, "_empty").enabled);
        Assert.AreEqual("3/3", Text(focus, "_progress"));
        Assert.AreEqual("활성", Text(focus, "_state"));
        CollectionAssert.AreEqual(new[] { true, true, false, true, false }, Shown("_nodes"));
        CollectionAssert.AreEqual(new[] { true, true, true, false }, Shown("_links"));

        _bar.Open(4);
        Assert.AreEqual("", Text(focus, "_name"));
        Assert.IsTrue(Field<TMPro.TMP_Text>(focus, "_empty").enabled);
        CollectionAssert.DoesNotContain(Shown("_nodes"), true);

        status.IsActive = false;
        status.Discovery = SynergyDiscoveryState.Revealed;
        Refresh(status);
        _bar.Open(0);
        Assert.AreEqual("", Text(focus, "_name"));
        Assert.IsTrue(Field<TMPro.TMP_Text>(focus, "_empty").enabled);
        Assert.AreEqual("", Text(focus, "_progress"));
        CollectionAssert.DoesNotContain(Shown("_links"), true);
    }

    // REL-TC-73. 요약을 교체하면 이전 회차의 수치가 남지 않는다.
    [Test]
    [SetCulture("ko-KR")]
    public void SummaryUsesLatestBonusesAndCombinedProtectionCount()
    {
        var state = new RelicStatSummary(new[]
        {
            new UserRelicDto { SlotIndex = 0, RelicId = "R11", MaxUses = 5, ConsumedUses = 4 },
            new UserRelicDto { SlotIndex = 3, RelicId = "R18", CurrentCharges = 2 }
        });
        state.Add("success_rate", 0.025m);
        state.Add("cost_reduction", 0.2m);
        state.Add("sale_bonus", 0.1m);
        _bar.Show(state);
        Assert.That(Text(_bar, "_summary"), Does.Contain("성공 +2.5%").And.Contain("비용 ×0.8")
            .And.Contain("판매 ×1.1").And.Contain("보호 3회"));
        _bar.Show(new RelicStatSummary(Array.Empty<UserRelicDto>()));
        Assert.That(Text(_bar, "_summary"), Does.Contain("보호 0회").And.Not.Contain("2.5%"));
    }

    // SYN-TC-56, 57, 61, 67. 같은 행이 공개 상태를 바꿔도 직전 이름과 색상을 노출하지 않는다.
    [Test]
    public void ReusedBadgeRestoresSilhouetteAndRevealsOnlyProgressAndHint()
    {
        var status = Active("S01");
        Refresh(status);
        var row = Field<SynergyBadgeView[]>(_panel, "_rows")[0];
        Assert.That(Text(row, "_details"), Does.Contain("3 / 3").And.Contain("재료 R01"));
        Assert.AreEqual(new Color32(255, 214, 90, 255), Tint(row, "_name"));
        status.IsActive = false;
        status.OwnedCount = 0;
        status.Discovery = SynergyDiscoveryState.Undiscovered;
        Refresh(status);
        Assert.AreEqual("???", Text(row, "_name"));
        Assert.AreEqual((Color32)Color.black, Tint(row, "_icon"));
        Assert.AreEqual("필요 유물 3개\n발견 힌트", Text(row, "_details"));
        status.Discovery = SynergyDiscoveryState.Revealed;
        status.OwnedCount = 1;
        Refresh(status);
        Assert.AreEqual((Color32)Color.white, Tint(row, "_icon"));
        Assert.That(Text(row, "_details"), Does.Contain("1 / 3").And.Contain("발견 힌트").And.Not.Contain("재료"));
    }

    // SYN-TC-56, 63, 70. 복원·해제 시 HUD만 갱신하고 완성 연출을 시작하지 않는다.
    [Test]
    public void RestoreAndDeactivateReuseHudWithoutCelebration()
    {
        var first = Active("S01");
        var second = Active("S03");
        Refresh(second, first);
        var hud = Field<SynergyBadgeView[]>(_panel, "_hud");
        Assert.AreEqual("활성 시너지 2개 · 이중 시너지", Text(_panel, "_activeCount"));
        Assert.AreEqual("이름 S01", Text(hud[0], "_name"));
        Assert.AreEqual("이름 S03", Text(hud[1], "_name"));
        Assert.AreEqual(new Color32(255, 242, 194, 255), Tint(hud[1], "_name"));
        var catalog = Field<SynergyVisualCatalog>(_panel, "_catalog");
        var icon = Field<Component>(hud[0], "_icon");
        Assert.AreEqual(catalog.Get("S01"), icon.GetType().GetProperty("sprite").GetValue(icon));
        first.IsActive = false;
        Refresh(second, first);
        Assert.AreEqual("이름 S03", Text(hud[0], "_name"));
        Assert.IsFalse(hud[1].gameObject.activeSelf);
        second.IsActive = false;
        Refresh(second, first);
        Assert.IsFalse(hud[0].gameObject.activeSelf);
        Assert.AreEqual("활성 시너지 0개", Text(_panel, "_activeCount"));
        Assert.IsNull(Field<SynergyChangeDto>(_panel, "_lastChange"));
    }

    [Test]
    public void ActiveBadgeLinksOnlyToOwnedMembersUntilRegistrationIsLost()
    {
        var status = Active("S01");
        _bar.Show(new RelicStatSummary(new[]
        {
            new UserRelicDto { RelicId = "R06", SlotIndex = 0 },
            new UserRelicDto { RelicId = "R07", SlotIndex = 1 },
            new UserRelicDto { RelicId = "R01", SlotIndex = 4 }
        }));
        Refresh(status);
        var badge = Field<SynergyBadgeView[]>(_panel, "_hud")[0];
        var pointer = new PointerEventData(null);
        badge.OnPointerEnter(pointer);
        Assert.That(Text(_bar, "_tooltip"), Does.Contain("3 / 3").And.Contain("효과").And.Contain("[R]"));
        void Tick() => typeof(RelicBarView).GetMethod("Update", Private).Invoke(_bar, null);
        var tooltip = Field<Component>(_bar, "_tooltip").transform.parent.gameObject;
        _bar.IsManagementBlocked = () => true;
        Tick();
        Assert.IsFalse(tooltip.activeSelf);
        status.EffectText = "변경된 효과";
        Refresh(status);
        _bar.IsManagementBlocked = () => false;
        Tick();
        Assert.IsTrue(tooltip.activeSelf);
        StringAssert.Contains("변경된 효과", Text(_bar, "_tooltip"));
        badge.OnPointerClick(pointer);
        Assert.AreEqual("유물 R01", Text(_bar, "_detailName"));
        Assert.IsTrue(_bar.TryDismissManagement());
        _bar.Show(new RelicStatSummary(Array.Empty<UserRelicDto>()));
        Assert.IsFalse(tooltip.activeSelf);
        badge.OnPointerClick(pointer);
        Assert.IsFalse(_bar.IsOpen);
        status.Discovery = SynergyDiscoveryState.Revealed;
        Refresh(status);
        Assert.IsFalse(badge.gameObject.activeSelf);
        Assert.That(Text(Field<SynergyBadgeView[]>(_panel, "_rows")[0], "_details"), Does.Not.Contain("효과"));
    }

    private static SynergyStatus Active(string id) => new SynergyStatus
    {
        SynergyId = id,
        IsActive = true,
        OwnedCount = 3,
        Discovery = SynergyDiscoveryState.Completed,
        EffectText = "효과"
    };

    private void Refresh(params SynergyStatus[] statuses)
    {
        var slots = new[]
        {
            new UserRelicDto { RelicId = "R01" },
            new UserRelicDto { RelicId = "R06", SlotIndex = 1 },
            new UserRelicDto { RelicId = "R07", SlotIndex = 2 },
            new UserRelicDto { RelicId = "R11", SlotIndex = 3 },
            new UserRelicDto { RelicId = "R18", SlotIndex = 4 }
        };
        int count = statuses.Length == 1 ? statuses[0].OwnedCount : 5;
        var summary = new RelicStatSummary(Array.FindAll(slots, slot => slot.SlotIndex < count));
        Set(_panel, "_status", new Func<UniTask<SynergyStatus[]>>(() => UniTask.FromResult(statuses)));
        Set(_panel, "_summary", new Func<int, UniTask<RelicStatSummary>>(_ => UniTask.FromResult(summary)));
        Set(_panel, "_combo", new Func<int>(() => 0));
        Set(_panel, "_hint", new Func<string, string>(_ => "발견 힌트"));
        Set(_panel, "_relicName", new Func<string, string>(id => "재료 " + id));
        Set(_panel, "_rule", new Func<string, SynergyDto>(id => new SynergyDto
        {
            SynergyId = id,
            Name = "이름 " + id,
            RequiredRelicIds = id == "S01" ? new[] { "R01", "R06", "R07" } : new[] { "R06", "R11", "R18" },
            ThemeColor = id == "S01" ? "#FFD65A" : "#FFF2C2",
            SortOrder = id == "S01" ? 1 : 2
        }));
        _panel.RefreshAsync().GetAwaiter().GetResult();
    }

    private static void Set(Component view, string field, object value) =>
        view.GetType().GetField(field, Private).SetValue(view, value);

    private static T Field<T>(Component view, string field) =>
        (T)view.GetType().GetField(field, Private).GetValue(view);

    private static string Text(Component view, string field) =>
        new SerializedObject(Field<Component>(view, field)).FindProperty("m_text").stringValue;

    private static Color32 Tint(Component view, string field)
    {
        var graphic = Field<Component>(view, field);
        return (Color)graphic.GetType().GetProperty("color").GetValue(graphic);
    }
}
