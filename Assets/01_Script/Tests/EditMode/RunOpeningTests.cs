using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class RunOpeningTests
{
    [Test]
    public void InterruptedOpeningRestoresHiddenAndTranslucentGroups()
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
            view.Play(requests, false);
            Assert.IsTrue(requests.IsInputLocked);
            Assert.AreEqual(0, forge.alpha);
            view.SendMessage("OnDisable");
            Assert.IsFalse(requests.IsInputLocked);
            Assert.AreEqual(0.45f, forge.alpha);
            Assert.AreEqual(0, hidden.alpha);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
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
