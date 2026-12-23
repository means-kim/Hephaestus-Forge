using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RunOpeningTests
{
    [TestCase(false, 30)]
    [TestCase(true, 60)]
    [TestCase(true, 120)]
    [TestCase(true, 144)]
    public void OpeningReleasesInputOnBoundaryAndRestoresInterruptedGroups(bool retry, int fps)
    {
        var root = new GameObject("Opening");
        try
        {
            var view = root.AddComponent<RunOpeningView>();
            var fields = new SerializedObject(view);
            GameObject Child(string name)
            {
                var child = new GameObject(name, typeof(RectTransform));
                child.transform.SetParent(root.transform);
                return child;
            }

            var forge = Child("Forge").AddComponent<CanvasGroup>();
            forge.alpha = 0.45f;
            var hidden = Child("Hidden").AddComponent<CanvasGroup>();
            hidden.alpha = 0;
            fields.FindProperty("_forge").objectReferenceValue = forge;
            fields.FindProperty("_dark").objectReferenceValue = Child("Dark").AddComponent<CanvasGroup>();
            fields.FindProperty("_sword").objectReferenceValue = Child("Sword").transform;
            fields.FindProperty("_line").objectReferenceValue = Child("Line");
            fields.FindProperty("_blocker").objectReferenceValue = Child("Blocker");
            var panels = fields.FindProperty("_panels");
            panels.arraySize = 1;
            panels.GetArrayElementAtIndex(0).objectReferenceValue = hidden;
            fields.ApplyModifiedPropertiesWithoutUndo();

            var requests = new RequestStatusManager();
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            int finished = 0;
            int started = 0;
            int equipment = 0;
            int cancelled = 0;
            view.Started += () => started++;
            view.EquipmentRequested += () => equipment++;
            view.Cancelled += () => cancelled++;
            view.Finished += () => finished++;
            view.Play(requests, retry);
            view.Play(requests, retry);
            Assert.AreEqual(1, started);
            Assert.AreEqual(retry ? 1 : 0, equipment);
            var advance = typeof(RunOpeningView).GetMethod("Advance", Flags);
            for (int i = 0; i < fps * (retry ? 1 : 5); i++)
            {
                Assert.IsTrue(requests.IsInputLocked);
                advance.Invoke(view, new object[] { 1f / fps });
                Assert.AreEqual(retry || i + 1 >= fps * 2 ? 1 : 0, equipment);
            }
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(1, finished);
            view.Cancel();
            Assert.Zero(cancelled);

            view.Play(requests, false);
            Assert.IsTrue(requests.IsInputLocked);
            Assert.AreEqual(0, forge.alpha);
            typeof(RunOpeningView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(0.45f, forge.alpha);
            Assert.AreEqual(0, hidden.alpha);

            var buffer = typeof(RunOpeningView).GetField("_panelAlpha", Flags);
            var first = buffer.GetValue(view);
            hidden.alpha = 0.7f;
            view.Play(requests, true);
            Assert.AreSame(first, buffer.GetValue(view));
            Object.DestroyImmediate(forge.gameObject);
            typeof(RunOpeningView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.AreEqual(0.7f, hidden.alpha);
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(1, finished);
            Assert.AreEqual(3, started);
            Assert.AreEqual(2, cancelled);
            Assert.AreEqual(2, equipment);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void HiddenAndResumeFramesCannotFinishOpening(bool retry)
    {
        float elapsed = RunOpeningView.FrameSeconds(30, false);
        Assert.AreEqual(0, elapsed);
        elapsed += RunOpeningView.FrameSeconds(30, true);
        Assert.That(elapsed, Is.GreaterThan(0).And.LessThan(RunOpeningView.Duration(retry)));
        Assert.AreEqual(0.02f, RunOpeningView.FrameSeconds(0.02f, true));
    }

    [TestCase(false, 5, 0.5f, 1.5f)]
    [TestCase(true, 1, 0, 0.8f)]
    public void IgnitionMatchesOpening(bool retry, float duration, float dark, float lit)
    {
        Assert.That(RunOpeningView.Duration(retry), Is.EqualTo(duration));
        Assert.That(RunOpeningView.Heat(retry, dark), Is.Zero);
        Assert.That(RunOpeningView.Heat(retry, lit), Is.EqualTo(1));
        Assert.That(RunOpeningView.Heat(retry, (dark + lit) / 2), Is.EqualTo(0.5f).Within(0.001f));
    }
}
