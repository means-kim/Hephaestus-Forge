using System;
using System.Collections.Generic;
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
