using System.Collections.Generic;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 저장 실패와 초기화 안내를 키보드로도 고를 수 있는지 선택 예약과 방향키 연결로 확인한다.
public class SaveMenuFocusTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> _created = new();

    [TearDown]
    public void Clean()
    {
        foreach (var item in _created)
        {
            // 부모와 함께 이미 지워진 자식은 건너뛴다.
            if (item != null)
            {
                Object.DestroyImmediate(item);
            }
        }
        _created.Clear();
    }

    [Test]
    public void FailedRequestSelectsRetryAndCancelReturnsToTitleButton()
    {
        var status = new RequestStatusManager();
        var root = Add("Status", null);
        var view = root.AddComponent<RequestStatusView>();
        Set(view, "_panel", Add("Panel", root.transform));
        Set(view, "_messageText", Add("Message", root.transform).AddComponent<TextMeshProUGUI>());
        var retry = AddButton(view, "_retryButton", root.transform);
        var title = AddButton(view, "_titleButton", root.transform);
        var confirm = AddButton(view, "_confirmButton", root.transform);
        var cancel = AddButton(view, "_cancelButton", root.transform);
        view.Initialize(new RequestStatusUseCase(status));
        AssertPair(retry, title);
        AssertPair(confirm, cancel);

        var choice = status.AskRetryAsync().GetAwaiter();
        Assert.AreSame(retry, Pending(view));
        title.onClick.Invoke();
        Assert.IsTrue(confirm.gameObject.activeSelf);
        Assert.AreSame(cancel, Pending(view));
        cancel.onClick.Invoke();
        Assert.IsTrue(retry.gameObject.activeSelf);
        Assert.AreSame(title, Pending(view));
        Assert.IsFalse(choice.IsCompleted);

        title.onClick.Invoke();
        confirm.onClick.Invoke();
        Assert.IsTrue(choice.IsCompleted);
        Assert.IsFalse(choice.GetResult());
        status.End();
        Assert.IsFalse(root.activeSelf);
        Assert.IsNull(Pending(view));
    }

    [Test]
    public void ResetWarningSelectsCancelAndClosingReturnsToMenu()
    {
        double now = 0;
        var actions = CreateReset(() => now, "SAVE_FAILED");
        var view = CreateScreen(actions, out var title, out var cancel, out var confirm);
        var start = title.transform.Find("Menu/Start").GetComponent<Button>();
        AssertAlone(cancel);
        AssertAlone(confirm);

        actions.Warn();
        Assert.AreSame(cancel, Pending(view));
        actions.BeginHold();
        Assert.IsNull(Pending(view));
        actions.Release();
        Assert.AreSame(cancel, Pending(view));
        ClearPending(title);
        cancel.onClick.Invoke();
        Assert.AreEqual(SaveScreenState.Closed, actions.State);
        Assert.IsNull(Pending(view));
        Assert.AreSame(start, Pending(title));

        actions.Warn();
        actions.BeginHold();
        now = 3;
        actions.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(SaveScreenState.Rejected, actions.State);
        Assert.AreSame(confirm, Pending(view));
        ClearPending(title);
        confirm.onClick.Invoke();
        Assert.AreEqual(SaveScreenState.Closed, actions.State);
        Assert.AreSame(start, Pending(title));
    }

    [Test]
    public void ConfirmBeforeLoginDoesNotSelectOldMenu()
    {
        double now = 0;
        var actions = CreateReset(() => now, RpcErrorCode.VersionConflict);
        var view = CreateScreen(actions, out var title, out _, out var confirm);
        actions.Warn();
        actions.BeginHold();
        now = 3;
        actions.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(SaveScreenState.Conflict, actions.State);
        Assert.AreSame(confirm, Pending(view));
        ClearPending(title);
        confirm.onClick.Invoke();
        Assert.AreEqual(SaveScreenState.SigningOut, actions.State);
        Assert.IsNull(Pending(view));
        Assert.IsNull(Pending(title));
    }

    private static SaveScreenUseCase CreateReset(System.Func<double> clock, string error)
    {
        var repository = new SaveResetRepository((rpc, run, version, payload) => UniTask.FromResult(
            new RpcResponseDto<SaveResetDto> { Success = false, ErrorCode = error }));
        string session = "session";
        var manager = new SaveScreenManager(
            repository, new RequestStatusManager(), new RunVersion(), () => session, () => true, clock);
        // 실제 로그아웃처럼 인증 정보를 먼저 지우고 화면은 통신이 끝날 때까지 기다린다.
        manager.RequireLogin += () => session = null;
        return new SaveScreenUseCase(manager);
    }

    private SaveScreenView CreateScreen(SaveScreenUseCase actions, out TitleView title, out Button cancel, out Button confirm)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var instance = Object.Instantiate(prefab);
        _created.Add(instance);
        title = instance.GetComponent<TitleView>();
        title.Show(false, false);

        var root = Add("Canvas", null);
        var view = root.AddComponent<SaveScreenView>();
        var dialog = Add("Dialog", root.transform);
        var hold = Add("Hold", dialog.transform);
        Set(view, "_dialog", dialog);
        Set(view, "_message", Add("Message", dialog.transform).AddComponent<TextMeshProUGUI>());
        Set(view, "_hold", hold.AddComponent<SaveResetHoldView>());
        Set(view, "_progress", Add("Progress", hold.transform).AddComponent<Image>());
        AddButton(view, "_reset", title.transform);
        cancel = AddButton(view, "_cancel", dialog.transform);
        confirm = AddButton(view, "_confirm", dialog.transform);
        view.Initialize(actions);
        return view;
    }

    private static void AssertPair(Button upper, Button lower)
    {
        AssertBorder(upper);
        AssertBorder(lower);
        Assert.AreEqual(Navigation.Mode.Explicit, upper.navigation.mode);
        Assert.AreEqual(Navigation.Mode.Explicit, lower.navigation.mode);
        Assert.AreSame(lower, upper.navigation.selectOnDown);
        Assert.AreSame(upper, lower.navigation.selectOnUp);
        Assert.IsNull(upper.navigation.selectOnUp);
        Assert.IsNull(lower.navigation.selectOnDown);
    }

    private static void AssertAlone(Button button)
    {
        AssertBorder(button);
        Assert.AreEqual(Navigation.Mode.Explicit, button.navigation.mode);
        Assert.IsNull(button.navigation.selectOnUp);
        Assert.IsNull(button.navigation.selectOnDown);
        Assert.IsNull(button.navigation.selectOnLeft);
        Assert.IsNull(button.navigation.selectOnRight);
    }

    private static void AssertBorder(Button button)
    {
        var focus = button.GetComponent<AudioToggleFocus>();
        Assert.NotNull(focus);
        // 같은 저장 안내 버튼에 다시 연결해도 기존 테두리 한 벌만 남아야 한다.
        var binding = typeof(RequestStatusView).Assembly.GetType("SaveButtonFocus", true);
        binding.GetMethod("Attach", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { button });
        Assert.AreEqual(1, button.GetComponents<AudioToggleFocus>().Length);
        Assert.AreEqual(4, button.transform.childCount);
        focus.OnSelect(null);
        foreach (Transform side in button.transform)
        {
            var image = side.GetComponent<Image>();
            Assert.IsTrue(image.enabled);
            Assert.IsFalse(image.raycastTarget);
        }
        focus.OnDeselect(null);
        foreach (Transform side in button.transform)
        {
            Assert.IsFalse(side.GetComponent<Image>().enabled);
        }
    }

    private static object Selection(object view) => view.GetType().GetField("_selection", Fields).GetValue(view);

    private static object Pending(object view)
    {
        var selection = Selection(view);
        return selection.GetType().GetField("_pending", Fields).GetValue(selection);
    }

    private static void ClearPending(object view)
    {
        var selection = Selection(view);
        selection.GetType().GetField("_pending", Fields).SetValue(selection, null);
    }

    private static void Set(object view, string field, object value) =>
        view.GetType().GetField(field, Fields).SetValue(view, value);

    private Button AddButton(object view, string field, Transform parent)
    {
        var button = Add(field, parent).AddComponent<Button>();
        button.targetGraphic = button.gameObject.AddComponent<Image>();
        Set(view, field, button);
        return button;
    }

    private GameObject Add(string name, Transform parent)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        _created.Add(item);
        return item;
    }
}
