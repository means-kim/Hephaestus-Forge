using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public class TutorialVisualTests
{
    [Test]
    public void WaitsForHistoryAndFirstSuccess()
    {
        var queue = new TutorialDisplayQueue();
        queue.Enqueue(new[] { "T05", "T04", "T02", "T04" });
        Assert.IsNull(queue.Current);
        queue.Load(new[] { "T02" }, false);
        Assert.IsTrue(queue.Mandatory);
        Assert.IsFalse(queue.Skip());
        Assert.IsNull(queue.Close(false));
        Assert.AreEqual("T01", queue.Close(true));
        Assert.AreEqual("T04", queue.Current);
        Assert.IsNull(queue.Close(true));
        Assert.AreEqual("T04", queue.Close(false));
        Assert.AreEqual("T05", queue.Close(false));
        Assert.IsNull(queue.Current);
    }

    [Test]
    public void SkipDiscardsUpcomingAndKeepsHelp()
    {
        var queue = new TutorialDisplayQueue();
        queue.Load(new[] { "T01" }, false);
        queue.Enqueue(new[] { "T11", "T12" });
        Assert.IsTrue(queue.Skip());
        Assert.IsNull(queue.Current);
        queue.Enqueue(new[] { "T14" });
        Assert.IsNull(queue.Current);
        var next = new TutorialDisplayQueue();
        next.Enqueue(new[] { "T02" });
        next.Load(new[] { "T01" }, true);
        Assert.IsNull(next.Current);
        Assert.IsNotEmpty(TutorialCopy.Get("T02").Hint);
    }

    // 이전 회차에서 저장된 T14는 +0에서 숨고, 다른 안내를 막지 않으며, +99에서 다시 보인다.
    [Test]
    public void StoredFinalGuideWaitsForFinalEquipment()
    {
        var queue = new TutorialDisplayQueue();
        queue.Load(new[] { "T01" }, false);
        queue.Enqueue(new[] { "T14" });
        queue.SetFinalReady(false);
        Assert.IsNull(queue.Current);
        queue.Enqueue(new[] { "T11" });
        Assert.AreEqual("T11", queue.Close(false));
        Assert.IsNull(queue.Close(false));
        Assert.IsTrue(queue.HasFinal);
        queue.SetFinalReady(true);
        Assert.AreEqual("T14", queue.Close(false));
        Assert.IsFalse(queue.HasFinal);
    }

    [Test]
    public void HasDialogueAndInstructionForEachStep()
    {
        for (int n = 1; n <= 14; n++)
        {
            var copy = TutorialCopy.Get($"T{n:00}");
            Assert.IsNotEmpty(copy.Line);
            Assert.IsNotEmpty(copy.Hint);
        }
        Assert.IsNull(TutorialCopy.Get("T15").Line);
    }

    // 문구에 적은 키는 실제 입력 설정과 같아야 한다. 보관은 Tab 상세 창에서 할 수 없다.
    [TestCase("T01", "Enhance", "<Keyboard>/space", "Space를 눌러")]
    [TestCase("T02", "Sell", "<Keyboard>/f", "F 키를 눌러")]
    [TestCase("T05", "StorageSlot1", "<Keyboard>/1", "숫자키 1~5로 장비를 보관")]
    [TestCase("T05", "StorageSlot5", "<Keyboard>/5", "숫자키 1~5로 장비를 보관")]
    [TestCase("T05", "OpenStorage", "<Keyboard>/tab", "Tab 키로 상세 창을 열어 교체하거나 판매")]
    public void InstructionMatchesShortcut(string id, string action, string path, string text)
    {
        string json = File.ReadAllText("Assets/Settings/InputSystem_Actions.inputactions");
        using var document = JsonDocument.Parse(json);
        bool bound = document.RootElement.GetProperty("maps").EnumerateArray()
            .SelectMany(map => map.GetProperty("bindings").EnumerateArray())
            .Where(binding => binding.GetProperty("action").GetString() == action)
            .Any(binding => binding.GetProperty("path").GetString() == path);
        Assert.IsTrue(bound);
        StringAssert.Contains(text, TutorialCopy.Get(id).Hint);
    }

    [Test]
    public void StrikeAreaLeavesPauseButtonClickable()
    {
        var root = new GameObject("Strike", typeof(RectTransform));
        try
        {
            var pause = new GameObject("Pause", typeof(RectTransform)).GetComponent<RectTransform>();
            pause.SetParent(root.transform);
            pause.position = new Vector3(500, 400);
            pause.sizeDelta = new Vector2(72, 72);
            var area = root.AddComponent<TutorialStrikeArea>();
            Assert.IsTrue(area.IsRaycastLocationValid(pause.position, null));
            RectTransform target = null;
            area.Initialize(() => target);
            Assert.IsTrue(area.IsRaycastLocationValid(pause.position, null));
            target = pause;
            Assert.IsFalse(area.IsRaycastLocationValid(pause.position, null));
            Assert.IsTrue(area.IsRaycastLocationValid(new Vector2(600, 400), null));
            pause.gameObject.SetActive(false);
            Assert.IsTrue(area.IsRaycastLocationValid(pause.position, null));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HelpDoesNotRepeatActiveGuideAndSurvivesReload()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            var status = new RequestStatusManager();
            view.Initialize(status, _ => null, () => "");
            int opened = 0;
            int completed = 0;
            view.HelpOpened += () => opened++;
            view.Completed += _ => completed++;
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T04" });

            // 떠 있는 안내와 같은 도움말은 겹쳐 열지 않는다. 한 번만 닫으면 끝난다.
            view.ShowHelp("T04");
            Assert.AreEqual(0, opened);
            view.ShowHelp("T02");
            view.ShowHelp("T04");
            Assert.AreEqual(1, opened);
            Assert.IsFalse(view.TryDismissHelp());
            Next(view);
            Assert.AreEqual(1, completed);
            Assert.IsFalse(Panel(view).activeSelf);

            view.ShowHelp("T02");
            view.LoadHistory(new[] { "T01", "T04" }, false);
            Assert.IsTrue(Panel(view).activeSelf);
            Assert.IsTrue(view.TryDismissHelp());
            Assert.IsFalse(Panel(view).activeSelf);
            Assert.AreEqual(1, completed);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void GuideClosesWhileBookHoldsInputLock()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            var status = new RequestStatusManager();
            view.Initialize(status, _ => null, () => "");
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T13", "T14" });
            string completed = null;
            bool skipped = false;
            view.Completed += id => completed = id;
            view.Skipped += () => skipped = true;
            using (status.LockInput())
            {
                Next(view);
                Assert.AreEqual("T13", completed);
                view.SkipAll();
            }
            Assert.IsTrue(skipped);
            Assert.IsFalse(Panel(view).activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HelpOpensOverGuideAndIgnoresLockedInput()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            var status = new RequestStatusManager();
            view.Initialize(status, _ => null, () => "");
            int opened = 0;
            string completed = null;
            view.HelpOpened += () => opened++;
            view.Completed += id => completed = id;

            // 이력을 받기 전과 첫 강화 중에는 열지 않는다.
            view.ShowHelp("T02");
            view.LoadHistory(new string[0], false);
            view.ShowHelp("T02");
            Assert.AreEqual(0, opened);
            view.FirstSucceeded();

            // 다른 안내 위에 열리고, 닫으면 그 안내로 돌아온다. 도움말은 완료로 세지 않는다.
            view.Enqueue(new[] { "T04" });
            view.ShowHelp("T07");
            Assert.AreEqual(TutorialCopy.Get("T07").Line, Line(view));
            Assert.IsFalse(Button(view, "_skip").activeSelf);
            Next(view);
            Assert.IsNull(completed);
            Assert.AreEqual(TutorialCopy.Get("T04").Line, Line(view));
            Next(view);
            Assert.AreEqual("T04", completed);

            // 잠금 중에 누른 도움말은 잠금이 풀린 뒤에도 뒤늦게 열리지 않는다.
            using (status.LockInput())
            {
                view.ShowHelp("T05");
            }
            Assert.IsFalse(Panel(view).activeSelf);
            Assert.AreEqual(1, opened);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("T02")]
    [TestCase("T05")]
    [TestCase("T07")]
    [TestCase("T08")]
    [TestCase("T12")]
    [TestCase("T13")]
    public void HelpStaysAvailableAfterSkippingAll(string id)
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            view.Initialize(new RequestStatusManager(), _ => null, () => "");
            int completed = 0;
            view.Completed += _ => completed++;
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T04", id });
            view.SkipAll();
            Assert.IsFalse(Panel(view).activeSelf);
            for (int i = 0; i < 2; i++)
            {
                view.ShowHelp(id);
                Assert.AreEqual(TutorialCopy.Get(id).Line, Line(view));
                Assert.IsFalse(Button(view, "_skip").activeSelf);
                Next(view);
                Assert.IsFalse(Panel(view).activeSelf);
                // 이어하기로 스킵 이력을 다시 받아도 같다.
                view.LoadHistory(new[] { "T01" }, true);
            }
            Assert.AreEqual(0, completed);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void FinalGuideFollowsCurrentRates()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            string rates = "성공 5%";
            view.Initialize(new RequestStatusManager(), _ => null, () => rates);
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T14" });
            var update = typeof(TutorialView).GetMethod("LateUpdate", Private);
            var hint = (TMPro.TMP_Text)Field(view, "_hint");
            StringAssert.EndsWith("\n성공 5%", hint.text);
            rates = "성공 7%";
            update.Invoke(view, null);
            StringAssert.EndsWith("\n성공 7%", hint.text);
            rates = "";
            update.Invoke(view, null);
            Assert.IsNull(view.Current);
            Assert.IsFalse(Panel(view).activeSelf);
            rates = "성공 9%";
            view.Refresh();
            Assert.AreEqual("T14", view.Current);
            StringAssert.EndsWith("\n성공 9%", hint.text);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void GuidePanelBlocksHiddenButtonsExceptDuringFirstStrike()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            view.Initialize(new RequestStatusManager(), _ => null, () => "");
            view.LoadHistory(new string[0], false);
            view.Enqueue(new[] { "T08" });
            var background = Panel(view).GetComponent<Graphic>();
            Assert.IsFalse(background.raycastTarget);
            view.FirstSucceeded();
            Assert.IsTrue(Panel(view).activeSelf);
            Assert.IsTrue(background.raycastTarget);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void RelicGuideAvoidsPopupButtonsThenPanelReturns()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            view.Initialize(new RequestStatusManager(), _ => null, () => "");
            var panel = (RectTransform)Panel(view).transform;
            float anchor = panel.anchorMin.y;
            var position = panel.anchoredPosition;
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T08", "T11" });

            // 1440×1080 캡처에서 잰 구매 버튼 윗변(-109)과 유물 창 닫기 버튼 아랫변(103). 화면 중앙이 0이다.
            Assert.AreEqual(0.5f, panel.anchorMin.y);
            Assert.AreEqual(0.5f, panel.anchorMax.y);
            Assert.Greater(panel.anchoredPosition.y + panel.rect.yMin, -109);
            Assert.Less(panel.anchoredPosition.y + panel.rect.yMax, 103);
            Next(view);
            Assert.AreEqual(anchor, panel.anchorMin.y);
            Assert.AreEqual(position, panel.anchoredPosition);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // GameScene의 1920×1080 배치에서 잰 유물 칸, 도감 버튼, 최종 강화 영역이다. 화면 중앙이 0이다.
    [TestCase("T08", 0, 440, 824, 144, true)]
    [TestCase("T13", 530, 435, 84, 84, false)]
    [TestCase("T14", 0, -282, 820, 300, false)]
    public void ArrowStaysOnScreenAndOutsideGuide(string id, float x, float y, float width, float height, bool below)
    {
        var screen = new GameObject("Screen", typeof(RectTransform));
        try
        {
            ((RectTransform)screen.transform).sizeDelta = new Vector2(1920, 1080);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab");
            var view = Object.Instantiate(prefab, screen.transform).GetComponentInChildren<TutorialView>(true);
            var target = (RectTransform)new GameObject("Target", typeof(RectTransform)).transform;
            target.SetParent(screen.transform, false);
            target.anchoredPosition = new Vector2(x, y);
            target.sizeDelta = new Vector2(width, height);
            view.Initialize(new RequestStatusManager(), _ => target, () => "성공 5%");
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { id });
            typeof(TutorialView).GetMethod("LateUpdate", Private).Invoke(view, null);

            var arrow = (RectTransform)Field(view, "_arrow");
            var panel = (RectTransform)Panel(view).transform;
            float center = screen.transform.InverseTransformPoint(arrow.position).y;
            float guideBottom = screen.transform.InverseTransformPoint(panel.position).y + panel.rect.yMin;
            Assert.LessOrEqual(center + 24, 540);
            Assert.AreEqual(below, center < y);
            Assert.AreEqual(below ? -1 : 1, arrow.localScale.y);
            if (id == "T14")
            {
                Assert.Greater(guideBottom, center + 24);
            }
        }
        finally
        {
            Object.DestroyImmediate(screen);
        }
    }

    [Test]
    public void ScenePausePanelStaysAboveGuideOnlyWhenChoiceIsNeeded()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        try
        {
            PauseRunView view = null;
            TutorialView guide = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                view = view != null ? view : root.GetComponentInChildren<PauseRunView>(true);
                guide = guide != null ? guide : root.GetComponentInChildren<TutorialView>(true);
            }
            var panel = (GameObject)Field(view, "_panel");
            var canvas = panel.GetComponent<Canvas>();
            int overlay = guide.GetComponentInParent<Canvas>(true).sortingOrder;
            var raise = typeof(PauseRunView).GetMethod("RaisePanel", Private);

            raise.Invoke(view, new object[] { PauseState.Paused });
            Assert.Greater(canvas.sortingOrder, overlay);
            raise.Invoke(view, new object[] { PauseState.Waiting });
            Assert.Less(canvas.sortingOrder, overlay);
            raise.Invoke(view, new object[] { PauseState.Failed });
            Assert.Greater(canvas.sortingOrder, overlay);
            Assert.IsNotNull(panel.GetComponent<GraphicRaycaster>());
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object Field(object owner, string name) => owner.GetType().GetField(name, Private).GetValue(owner);

    private static GameObject Panel(TutorialView view) => (GameObject)Field(view, "_panel");

    private static GameObject Button(TutorialView view, string name) => ((Button)Field(view, name)).gameObject;

    private static string Line(TutorialView view) => ((TMPro.TMP_Text)Field(view, "_line")).text;

    private static void Next(TutorialView view) => typeof(TutorialView).GetMethod("Next", Private).Invoke(view, null);
}
