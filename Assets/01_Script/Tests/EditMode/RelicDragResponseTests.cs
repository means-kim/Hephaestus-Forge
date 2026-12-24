using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Response = RpcResponseDto<MoveRelicResponseDto>;

public class RelicDragResponseTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;
    private RelicBarView _bar;
    private RequestStatusManager _status;
    private RelicStatSummary _current;
    private RelicStatSummary _after;
    private object _pointer;
    private List<UniTaskCompletionSource<Response>> _moves;
    private UniTaskCompletionSource<RelicStatSummary> _summary;

    [SetUp]
    public void SetUp()
    {
        _root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab"));
        _bar = _root.GetComponentInChildren<RelicBarView>(true);
        _status = new RequestStatusManager();
        _moves = new List<UniTaskCompletionSource<Response>>();
        _summary = new UniTaskCompletionSource<RelicStatSummary>();
        _current = Layout(0);
        _after = Layout(2);
        Set("_status", _status);
        Set("_definition", new Func<string, RelicDto>(id => new RelicDto { RelicId = id, Name = id }));
        Set("_grade", new Func<string, RelicGradeDto>(_ => new RelicGradeDto { ColorHex = "#FFFFFF" }));
        Set("_move", new Func<int, int, UniTask<Response>>((from, to) =>
        {
            var source = new UniTaskCompletionSource<Response>();
            _moves.Add(source);
            return source.Task;
        }));
        Set("_preview", new Func<int, int, int, UniTask<RelicMovePreview>>((from, to, combo) =>
            UniTask.FromResult(new RelicMovePreview { Before = _current, After = _after })));
        Set("_readSummary", new Func<int, UniTask<RelicStatSummary>>(_ => _summary.Task));
        _bar.Show(_current);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    [Test]
    public void DestroyedCachedSlotIsSkippedBeforeReadingItsTransform()
    {
        var slot = Get<RelicSlotView[]>("_views")[0];
        Object.DestroyImmediate(slot);
        Assert.IsTrue(slot == null);
        Assert.IsFalse(ReferenceEquals(slot, null));
        _bar.AcquireAsync(new ShopResponseDto { RelicSlot = 0 }).GetAwaiter().GetResult();
        _bar.Show(_current);
        Assert.AreEqual(4, Get<RelicSlotView[]>("_views").Length);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void InterruptedAcquisitionCannotHandOffToSynergyOrCodex(bool reopen)
    {
        var animation = new UniTaskCompletionSource();
        var purchase = new ShopResponseDto
        {
            Synergy = new SynergyChangeDto { Activated = new[] { new SynergyActivationDto { SynergyId = "S01" } } },
            CodexEvents = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>("[{}]")
        };
        var wait = typeof(RelicBarView).GetMethod("AwaitAcquisitionAsync", Private);
        int callbacks = 0;
        var task = ShopEffectView.PlayPurchaseAsync(purchase,
            _ => (UniTask)wait.Invoke(_bar, new object[] { Get<int>("_purchaseVersion"), animation.Task }),
            _ => { callbacks++; return UniTask.CompletedTask; },
            _ => { callbacks++; return UniTask.CompletedTask; });
        if (reopen)
        {
            typeof(RelicBarView).GetMethod("OnDisable", Private).Invoke(_bar, null);
        }
        else
        {
            _bar.AcquireAsync(new ShopResponseDto { RelicSlot = -1 }).GetAwaiter().GetResult();
        }

        animation.TrySetResult();
        Assert.Catch<OperationCanceledException>(() => task.GetAwaiter().GetResult());
        Assert.That(callbacks, Is.Zero);
    }

    [Test]
    public void HoverUsesConfirmedLayoutWithoutAnotherPointerEnter()
    {
        var slot = Get<RectTransform>("_slots").GetChild(2).GetComponent<RelicSlotView>();
        StartDrag();
        typeof(RelicSlotView).GetMethod("OnPointerEnter").Invoke(slot, new[] { _pointer });
        Drop();
        AssertClean();
        _moves[0].TrySetResult(new Response { Success = true });
        _summary.TrySetResult(_after);
        var tooltip = Get<TMPro.TMP_Text>("_tooltip");
        Assert.IsTrue(tooltip.transform.parent.gameObject.activeSelf);
        StringAssert.Contains("R15", tooltip.text);
        StringAssert.DoesNotContain("이동 후 예상", tooltip.text);
        typeof(RelicSlotView).GetMethod("OnPointerExit").Invoke(slot, new[] { _pointer });
        _bar.Show(_after);
        AssertClean();
    }

    [Test]
    public void StationaryPointerRestoresCurrentValuesAndManagementHintAfterUnlock()
    {
        var slot = Get<RectTransform>("_slots").GetChild(1).GetComponent<RelicSlotView>();
        var tooltip = Get<TMPro.TMP_Text>("_tooltip");
        void Tick() => typeof(RelicBarView).GetMethod("Update", Private).Invoke(_bar, null);
        slot.OnPointerEnter(null);
        StringAssert.Contains("×1.75", tooltip.text);
        using (_status.LockInput())
        {
            var changed = Layout(0);
            changed.Slots[1].Multiplier = 1m;
            _bar.Show(changed);
            Tick();
            AssertClean();
        }
        _bar.IsManagementBlocked = () => true;
        Tick();
        Assert.IsTrue(tooltip.transform.parent.gameObject.activeSelf);
        Assert.That(tooltip.text, Does.Contain("효과 ×1").And.Not.Contain("1.75").And.Not.Contain("[R]"));
        _bar.IsManagementBlocked = () => false;
        Tick();
        StringAssert.Contains("[R]", tooltip.text);
        slot.OnPointerExit(null);
        Tick();
        AssertClean();
    }

    [Test]
    public void ResizeBeforeDropClearsPreviewWithoutMoving()
    {
        StartDrag();
        typeof(RelicBarView).GetMethod("OnRectTransformDimensionsChange", Private).Invoke(_bar, null);
        Drop();
        AssertClean();
        Assert.IsEmpty(_moves);
    }

    [Test]
    public void ResizeFitsManagementWithoutShrinkingBlockerOrCoveringDetail()
    {
        var root = (RectTransform)_root.transform;
        root.sizeDelta = new Vector2(1920, 1080);
        _bar.Open(0);
        var modal = (RectTransform)Get<GameObject>("_popup").transform;
        var panel = (RectTransform)modal.GetChild(0);
        Vector2 origin = panel.anchoredPosition;
        void Resize(int width, int height)
        {
            root.sizeDelta = new Vector2(width, height);
            typeof(RelicBarView).GetMethod("OnRectTransformDimensionsChange", Private).Invoke(_bar, null);
            typeof(RelicBarView).GetMethod("Update", Private).Invoke(_bar, null);
        }
        Resize(1080, 1920);
        _bar.Hover(0);
        Assert.IsFalse(Get<Component>("_tooltip").transform.parent.gameObject.activeSelf);
        Assert.AreEqual(Vector3.one, modal.localScale);
        foreach (RectTransform child in modal)
        {
            float edge = Mathf.Abs(child.anchoredPosition.x) + child.rect.width * child.localScale.x / 2;
            Assert.LessOrEqual(edge, 540.01f);
        }
        Resize(1920, 1080);
        Assert.AreEqual(origin, panel.anchoredPosition);
        Assert.AreEqual(Vector3.one, panel.localScale);
    }

    [Test]
    public void LockImmediatelyBeforeDropClearsPreviewWithoutSending()
    {
        StartDrag();
        Assert.IsTrue(Line(0, "_rightLink"));
        Assert.IsTrue(Line(1, "_previewLink"));
        using (_status.LockInput())
        {
            Drop();
            AssertClean();
            Assert.IsEmpty(_moves);
            Assert.IsTrue(_status.IsInputLocked);
        }
        StartDrag();
        Assert.IsTrue(Get<Component>("_ghost").gameObject.activeSelf);
    }

    [Test]
    public void ShopBlocksManagementButAllowsMovingRelics()
    {
        bool shopping = true;
        _bar.IsManagementBlocked = () => shopping;
        Assert.IsFalse(_bar.CanToggleManagement);
        var notifications = new List<bool>();
        _bar.PopupChanged += notifications.Add;
        _bar.Open(0);
        typeof(RelicBarView).GetMethod("Toggle", Private).Invoke(_bar, null);
        Assert.IsFalse(_bar.IsOpen);
        Assert.IsEmpty(notifications);

        StartDrag();
        Drop();
        Assert.AreEqual(1, _moves.Count);
        _moves[0].TrySetResult(null);
        shopping = false;
        Assert.IsFalse(_bar.IsOpen);
        Assert.IsTrue(_bar.CanToggleManagement);
        _bar.Open(0);
        Assert.IsTrue(_bar.IsOpen);
        shopping = true;
        Assert.IsTrue(_bar.CanToggleManagement);
        typeof(RelicBarView).GetMethod("Toggle", Private).Invoke(_bar, null);
        Assert.IsFalse(_bar.CanToggleManagement);
        CollectionAssert.AreEqual(new[] { true, false }, notifications);
    }

    [Test]
    public void ClosingPopupInvalidatesDragAndReleasesPopupInput()
    {
        var notifications = new List<bool>();
        _bar.PopupChanged += notifications.Add;
        _bar.Open(0);
        StartDrag();
        typeof(RelicBarView).GetMethod("Toggle", Private).Invoke(_bar, null);
        Drop();
        AssertClean();
        Assert.IsEmpty(_moves);
        CollectionAssert.AreEqual(new[] { true, false }, notifications);
    }

    [TestCase("rejected")]
    [TestCase("stale")]
    [TestCase("cancelled")]
    public void OnlyRejectionShowsFailureAndAllAllowRetry(string outcome)
    {
        StartDrag();
        Drop();
        if (outcome == "cancelled")
        {
            _moves[0].TrySetCanceled();
        }
        else
        {
            _moves[0].TrySetResult(outcome == "stale" ? null : new Response { Success = false });
        }

        AssertClean();
        Assert.AreSame(_current, Get<RelicStatSummary>("_state"));
        var summary = new SerializedObject(Get<Component>("_summary")).FindProperty("m_text").stringValue;
        Assert.AreEqual(outcome == "rejected", summary.StartsWith("이동하지 못했습니다."));
        StartDrag();
        Drop();
        Assert.AreEqual(2, _moves.Count);
        _moves[1].TrySetCanceled();
    }

    [Test]
    public void LatePreviewAfterDisableCannotRestoreGhostOrConnection()
    {
        var preview = new UniTaskCompletionSource<RelicMovePreview>();
        Set("_preview", new Func<int, int, int, UniTask<RelicMovePreview>>((from, to, combo) => preview.Task));
        StartDrag();
        typeof(RelicBarView).GetMethod("OnDisable", Private).Invoke(_bar, null);
        _bar.Show(_after);
        preview.TrySetResult(new RelicMovePreview { Before = _current, After = _after });
        Drop();
        AssertClean();
        Assert.IsTrue(Line(1, "_rightLink"));
        Assert.IsEmpty(_moves);
    }

    [Test]
    public void PreviousResponseCannotUnlockNewMoveOrReplaceNewLayout()
    {
        StartDrag();
        Drop();
        var next = Layout(0);
        _bar.Show(next);
        StartDrag();
        Drop();
        Assert.AreEqual(2, _moves.Count);
        _moves[0].TrySetResult(new Response { Success = true });
        StartDrag();
        AssertClean();
        Assert.AreSame(next, Get<RelicStatSummary>("_state"));
        _moves[1].TrySetResult(new Response { Success = true });
        _summary.TrySetResult(_after);
        Assert.AreSame(_after, Get<RelicStatSummary>("_state"));
        Assert.IsTrue(Line(1, "_rightLink"));
    }

    [Test]
    public void RefreshInvalidatesDragAndLateSummaryCannotRollBackLayout()
    {
        StartDrag();
        var refresh = _bar.RefreshAsync(0);
        Drop();
        StartDrag();
        AssertClean();
        Assert.IsEmpty(_moves);
        _bar.Show(_after);
        _summary.TrySetResult(_current);
        refresh.GetAwaiter().GetResult();
        Assert.AreSame(_after, Get<RelicStatSummary>("_state"));
    }

    // 위치 변경 버튼은 드래그와 같은 이동 요청 한 번만 보낸다.
    [Test]
    public void MoveButtonPreviewsAndSendsOneMoveOrCancels()
    {
        var sent = new List<(int From, int To)>();
        Set("_move", new Func<int, int, UniTask<Response>>((from, to) =>
        {
            sent.Add((from, to));
            return UniTask.FromResult<Response>(null);
        }));
        void Press() => typeof(RelicBarView).GetMethod("ToggleMove", Private).Invoke(_bar, null);
        _bar.Open(0);
        Press();
        _bar.Hover(2);
        Assert.IsTrue(Get<Component>("_tooltip").transform.parent.gameObject.activeSelf);
        Assert.IsTrue(Line(1, "_previewLink"));
        Press();
        AssertClean();
        _bar.Open(2);
        Assert.IsEmpty(sent);

        _bar.Open(0);
        Press();
        _bar.Open(0);
        Assert.IsEmpty(sent);

        Press();
        _bar.Hover(2);
        _bar.Open(2);
        AssertClean();
        CollectionAssert.AreEqual(new[] { (0, 2) }, sent);
        _bar.Open(1);
        Assert.AreEqual(1, sent.Count);

        Press();
        _bar.TryDismissManagement();
        _bar.Open(2);
        Assert.AreEqual(1, sent.Count);
    }

    // 안내 강조는 관리창이 덮은 바가 아니라 지금 보이는 칸을 따라간다.
    [TestCase(1920, 1080)]
    [TestCase(1440, 1080)]
    public void TutorialTargetFollowsVisibleSlots(float width, float height)
    {
        ((RectTransform)_root.transform).sizeDelta = new Vector2(width, height);
        var target = Get<RectTransform>("_tutorialTarget");
        var bar = (RectTransform)Get<RectTransform>("_slots").parent;
        AssertArea(bar, target);
        _bar.Open(0);
        AssertArea(Get<RectTransform>("_panelSlots"), target);
        _bar.TryDismissManagement();
        AssertArea(bar, target);
    }

    private static void AssertArea(RectTransform expected, RectTransform actual)
    {
        Assert.Less(Vector2.Distance(Area(expected).min, Area(actual).min), 0.1f);
        Assert.Less(Vector2.Distance(Area(expected).max, Area(actual).max), 0.1f);
    }

    // 관리 중 예상 효과는 선택 유물의 설명 영역에만 뜨고, 관리창을 닫으면 원래 툴팁 자리로 돌아간다.
    [TestCase(1920, 1080)]
    [TestCase(1440, 1080)]
    public void ManagementPreviewLeavesCloseSynergyAndSlotsVisible(float width, float height)
    {
        var canvas = new GameObject("RelicTest", typeof(Canvas));
        try
        {
            var screen = new GameObject("Screen", typeof(RectTransform)).GetComponent<RectTransform>();
            screen.SetParent(canvas.transform, false);
            screen.sizeDelta = new Vector2(width, height);
            _bar.transform.SetParent(screen, false);
            var text = Get<TMPro.TMP_Text>("_tooltip");
            var hint = (RectTransform)text.transform.parent;
            _bar.Hover(1);
            Vector3 position = hint.localPosition;
            Rect original = hint.rect;
            Vector2 body = text.rectTransform.rect.size;
            Vector3 scale = hint.localScale;

            // 증폭 대상 네 개가 모두 바뀌는 가장 긴 문구를 넣는다.
            RelicStatSummary State(decimal multiplier) => new RelicStatSummary(new[] { "R15", "R08", "R14", "R11", "R18" }
                .Select((id, i) => new UserRelicDto { SlotIndex = i, RelicId = id, Multiplier = i == 0 ? 1m : multiplier }).ToArray());
            _current = State(1m);
            _after = State(1.75m);
            Set("_definition", new Func<string, RelicDto>(id => new RelicDto { RelicId = id, Name = "헤파이스토스의 심장" }));
            _bar.Show(_current);
            _bar.Open(0);
            var pages = Get<RelicPanelPages>("_pages");
            typeof(RelicPanelPages).GetMethod("Toggle", Private).Invoke(pages, null);
            var synergies = pages.transform.Find("SynergyPanel").gameObject;
            Assert.IsTrue(synergies.activeSelf);
            StartDrag();
            Assert.IsFalse(synergies.activeSelf);

            Assert.IsTrue(hint.gameObject.activeSelf);
            StringAssert.Contains("이동 후 예상", text.text);
            text.ForceMeshUpdate(true, true);
            Assert.IsFalse(text.isTextOverflowing);
            Assert.LessOrEqual(text.textBounds.size.y, text.rectTransform.rect.height);
            Rect shown = Area(hint);
            Rect detail = Area(Get<RectTransform>("_previewArea"));
            Assert.AreEqual(detail.center.x, shown.center.x, 0.1f);
            Assert.AreEqual(detail.center.y, shown.center.y, 0.1f);
            Assert.AreEqual(detail.width, shown.width, 0.1f);
            Assert.AreEqual(detail.height, shown.height, 0.1f);
            Rect bounds = Area(screen);
            Assert.IsTrue(bounds.Contains(shown.min));
            Assert.IsTrue(bounds.Contains(shown.max));
            foreach (string field in new[] { "_close", "_closeIcon", "_moveButton", "_summary" })
            {
                Assert.IsFalse(shown.Overlaps(Area((RectTransform)Get<Component>(field).transform)), field);
            }
            foreach (Transform slot in Get<RectTransform>("_panelSlots"))
            {
                Assert.IsFalse(shown.Overlaps(Area((RectTransform)slot)), slot.name);
            }
            foreach (var graphic in hint.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                Assert.IsFalse(graphic.raycastTarget, graphic.name);
            }

            _bar.TryDismissManagement();
            Assert.IsFalse(hint.gameObject.activeSelf);
            _bar.Hover(1);
            Assert.Less(Vector3.Distance(position, hint.localPosition), 0.01f);
            Assert.AreEqual(original, hint.rect);
            Assert.AreEqual(body, text.rectTransform.rect.size);
            Assert.AreEqual(scale, hint.localScale);
        }
        finally
        {
            // TearDown이 같은 프리팹을 정리할 수 있게 분리한 뒤 화면 틀만 지운다.
            _bar.transform.SetParent(null, false);
            Object.DestroyImmediate(canvas);
        }
    }

    private static Rect Area(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        return new Rect(corners[0], corners[2] - corners[0]);
    }

    // 테스트 어셈블리에 uGUI 의존성을 추가하지 않고 실제 포인터 진입점을 호출한다.
    private void StartDrag()
    {
        var begin = typeof(RelicBarView).GetMethod("Begin");
        _pointer = Activator.CreateInstance(begin.GetParameters()[1].ParameterType, new object[] { null });
        begin.Invoke(_bar, new[] { (object)0, _pointer });
        _bar.Hover(2);
    }

    private void Drop() => typeof(RelicBarView).GetMethod("Drop").Invoke(_bar, new[] { (object)2, _pointer });

    private void AssertClean()
    {
        Assert.IsFalse(Get<Component>("_ghost").gameObject.activeSelf);
        Assert.IsFalse(Get<Component>("_tooltip").transform.parent.gameObject.activeSelf);
        Assert.IsFalse(Line(1, "_previewLink"));
        Assert.IsFalse(Line(2, "_previewHighlight"));
    }

    private bool Line(int index, string field)
    {
        var slot = Get<RectTransform>("_slots").GetChild(index).GetComponent("RelicSlotView");
        return ((Behaviour)new SerializedObject(slot).FindProperty(field).objectReferenceValue).enabled;
    }

    private T Get<T>(string name) => (T)typeof(RelicBarView).GetField(name, Private).GetValue(_bar);
    private void Set(string name, object value) => typeof(RelicBarView).GetField(name, Private).SetValue(_bar, value);

    private static RelicStatSummary Layout(int source) => new RelicStatSummary(new[]
    {
        new UserRelicDto { SlotIndex = source, RelicId = "R15", Multiplier = 1m },
        new UserRelicDto { SlotIndex = 1, RelicId = "R01", Multiplier = 1.75m }
    });
}
