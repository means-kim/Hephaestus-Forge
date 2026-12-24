using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 창을 다시 고르는 클릭이 안내와 일시정지 버튼을 누르지 않는지 본다.
public class FocusReturnTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    // 프레임마다 누르고 있는지를 넘긴다. 클릭은 뗀 프레임에 처리되고 그 프레임이 끝난 뒤 풀린다.
    [TestCase("", 2)]
    [TestCase("1", 2)]
    [TestCase("11111", 6)]
    [TestCase("01", 3)]
    [TestCase("011", 4)]
    [TestCase("001", 2)]
    public void BlocksOnlyClickThatReturnsFocus(string held, int blocked)
    {
        var guard = new FocusReturnGuard();
        guard.Tick(true);
        Assert.IsFalse(guard.IsBlocking);
        guard.Return();
        int frames = 0;
        while (guard.IsBlocking)
        {
            guard.Tick(frames < held.Length && held[frames] == '1');
            frames++;
        }
        Assert.AreEqual(blocked, frames);
        guard.Tick(true);
        Assert.IsFalse(guard.IsBlocking);
    }

    [TestCase("OnApplicationFocus", true)]
    [TestCase("OnApplicationPause", false)]
    public void ReturnClickKeepsGuideUntilNextClick(string signal, bool returned)
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            view.Initialize(new RequestStatusManager(), _ => null, () => "");
            view.LoadHistory(new[] { "T01" }, false);
            view.Enqueue(new[] { "T02", "T04" });
            int skipped = 0;
            view.Skipped += () => skipped++;
            var next = (Button)typeof(TutorialView).GetField("_next", Private).GetValue(view);
            next.onClick.RemoveAllListeners();
            typeof(TutorialView).GetMethod("Awake", Private).Invoke(view, null);

            typeof(TutorialView).GetMethod(signal, Private).Invoke(view, new object[] { returned });
            next.onClick.Invoke();
            view.SkipAll();
            Assert.AreEqual("T02", view.Current);
            Assert.AreEqual(0, skipped);

            var guard = (FocusReturnGuard)typeof(TutorialView).GetField("_returned", Private).GetValue(view);
            guard.Tick(false);
            guard.Tick(false);
            next.onClick.Invoke();
            Assert.AreEqual("T04", view.Current);
            view.SkipAll();
            Assert.AreEqual(1, skipped);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
