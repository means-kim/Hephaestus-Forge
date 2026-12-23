using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Phase = EndingSequence.Phase;

public class EndingPanelTests
{
    [Test]
    public void DestroyingOverlayFirstStillReleasesInput()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var requests = new RequestStatusManager();
            view.Play(requests, Phase.Story, 1, 0, "1분", "10", "", false, "", "");
            Assert.IsTrue(requests.IsInputLocked);
            Object.DestroyImmediate(instance.transform.Find("Overlay").gameObject);
            view.Stop();
            view.Stop();
            Assert.IsFalse(requests.IsInputLocked);
            Assert.IsFalse(view.IsPlaying);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(Phase.Detail)]
    [TestCase(Phase.Codex)]
    public void InterruptedPanelsStayOffWhenStoryStarts(Phase stop)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var overlay = instance.transform.Find("Overlay");
            var requests = new RequestStatusManager();
            int stories = 0;
            view.Entered += phase =>
            {
                if (phase == Phase.Story)
                {
                    stories++;
                }
            };
            void Play(Phase phase) => view.Play(requests, phase, 1, 0, "1분", "100", "장비", true, "", "");

            Play(Phase.Birth);
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            sequence.Tick(7);
            typeof(EndingView).GetMethod("ShowPhase", Flags).Invoke(view, null);
            Assert.IsTrue(overlay.Find("Detail").gameObject.activeSelf);
            Assert.IsFalse(overlay.Find("Completion").gameObject.activeSelf);
            if (stop == Phase.Codex)
            {
                sequence.ReadInput(false, false);
                sequence.ReadInput(true, true);
                typeof(EndingView).GetMethod("ShowPhase", Flags).Invoke(view, null);
                Assert.IsFalse(overlay.Find("Detail").gameObject.activeSelf);
                Assert.IsTrue(overlay.Find("Completion").gameObject.activeSelf);
            }

            typeof(EndingView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.IsFalse(requests.IsInputLocked);
            foreach (string name in new[] { "Birth", "Detail", "Completion", "Story", "Credits" })
            {
                Assert.IsFalse(overlay.Find(name).gameObject.activeSelf, name);
            }
            Play(Phase.Story);
            Play(Phase.Story);
            Assert.AreEqual(1, stories);
            Assert.IsTrue(overlay.Find("Story").gameObject.activeInHierarchy);
            typeof(EndingView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
