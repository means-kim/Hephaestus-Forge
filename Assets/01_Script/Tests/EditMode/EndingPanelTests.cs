using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Phase = EndingSequence.Phase;

public class EndingPanelTests
{
    // 1280×720은 1920×1080과 같은 기준 좌표를 쓴다. 4:3은 높이와 중간값 맞춤을 모두 확인한다.
    [TestCase(1920, 1080)]
    [TestCase(1440, 1080)]
    [TestCase(1662, 1247)]
    public void MonologueStaysOnOneLineInsideScroll(int width, int height)
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = new GameObject("Root", typeof(Canvas));
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
            var view = Object.Instantiate(prefab, root.transform).GetComponent<EndingView>();
            var area = (RectTransform)view.transform;
            area.anchorMin = area.anchorMax = new Vector2(0.5f, 0.5f);
            area.sizeDelta = new Vector2(width, height);
            view.Play(new RequestStatusManager(), Phase.Story, 1, 0, "1분", "100", "", "", "run", null);
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            var subtitle = view.transform.Find("Overlay/Story/Subtitle").GetComponent<TMPro.TMP_Text>();
            var scroll = (RectTransform)view.transform.Find("Overlay/Story/Forge/Scroll");
            var label = scroll.Find("Monologue").GetComponent<TMPro.TMP_Text>();
            Assert.AreEqual("1번의 망치질.", subtitle.text);
            Assert.IsEmpty(label.text);
            foreach (float time in new[] { 11.5f, 14.5f, 17.5f })
            {
                sequence.Tick(time - sequence.Age);
                typeof(EndingView).GetMethod("Draw", Flags).Invoke(view, null);
                Assert.IsEmpty(subtitle.text);
                Assert.AreEqual(1, label.alpha);
                label.ForceMeshUpdate(true, true);
                Assert.AreEqual(1, label.textInfo.lineCount, label.text);
                Assert.IsFalse(label.isTextOverflowing, label.text);
                Assert.LessOrEqual(label.textBounds.size.x, label.rectTransform.rect.width, label.text);
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height, label.text);
            }
            StringAssert.Contains("<color=#97712C>손</color>", label.text);
            Assert.LessOrEqual(scroll.rect.width, width);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void SwordFloatsAboveAnvilBehindScroll()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var forge = instance.transform.Find("Overlay/Story/Forge");
            var stage = forge.GetComponent<EndingStageView>();
            var sword = (RectTransform)forge.Find("SwordPivot/Sword");
            stage.Draw(0);
            Assert.AreEqual(0, sword.anchoredPosition.y, 0.001f);
            stage.Draw(1);
            Assert.Greater(sword.anchoredPosition.y, 0);
            Assert.AreEqual(forge.childCount - 1, forge.Find("Scroll").GetSiblingIndex());
            Assert.Less(forge.Find("Anvil").GetSiblingIndex(), forge.Find("SwordPivot").GetSiblingIndex());
            foreach (var image in forge.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                Assert.IsNotNull(image.sprite, image.name);
                Assert.IsFalse(image.raycastTarget, image.name);
            }
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void FirstSwordDetailFitsItsAreaWithoutLosingText()
    {
        var root = new GameObject("Root", typeof(Canvas));
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
            var view = Object.Instantiate(prefab, root.transform).GetComponent<EndingView>();
            view.Play(new RequestStatusManager(), Phase.Birth, 1, 0, "1분", "100",
                EndingBinder.Description, EndingBinder.Quote, "run", null);
            var label = view.transform.Find("Overlay/Detail/Description").GetComponent<TMPro.TMP_Text>();
            StringAssert.Contains(EndingBinder.Description, label.text);
            StringAssert.Contains(EndingBinder.Quote, label.text);
            StringAssert.EndsWith("— 헤파이스토스", label.text);
            var area = label.rectTransform.rect;
            float height = label.GetPreferredValues(label.text, area.width, Mathf.Infinity).y;
            Assert.LessOrEqual(height, area.height);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ImmediateCodexKeepsMusicParentActiveAndRepeatedClicksCannotSkip()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var music = instance.transform.Find("Overlay/Music");
            var viewport = (RectTransform)instance.transform.Find("Overlay/Credits");
            viewport.anchorMin = viewport.anchorMax = Vector2.zero;
            viewport.sizeDelta = new Vector2(1920, 1080);
            var requests = new RequestStatusManager();
            var phases = new System.Collections.Generic.List<Phase>();
            view.Entered += phases.Add;
            int finished = 0;
            view.Finished += () => finished++;
            int calls = 0;
            bool musicActive = false;
            view.Play(requests, Phase.Birth, 1, 0, "1분", "100", "", "", "run", id =>
            {
                calls++;
                musicActive = music.gameObject.activeInHierarchy;
                return UniTask.CompletedTask;
            });
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            void Frame() => typeof(EndingView).GetMethod("Advance", Flags).Invoke(view, new object[] { 0.1f, true });
            void Click() => typeof(EndingView).GetMethod("Click", Flags).Invoke(view, null);
            sequence.Tick(6.95f);
            Frame();
            var next = (UnityEngine.UI.Button)typeof(EndingView).GetField("_continue", Flags).GetValue(view);
            Assert.AreEqual(Phase.Detail, sequence.Current);
            Assert.IsFalse(next.interactable);
            Frame();
            Assert.IsTrue(next.interactable);
            next.onClick.Invoke();
            Frame();
            Assert.AreEqual(1, calls);
            Assert.IsTrue(musicActive);
            Assert.IsTrue(music.gameObject.activeInHierarchy);
            foreach (Phase phase in new[] { Phase.Story, Phase.Credits })
            {
                Click();
                Click();
                Frame();
                Assert.AreEqual(phase, sequence.Current);
                Assert.IsTrue(requests.IsInputLocked);
                float duration = phase == Phase.Story ? 20 : sequence.CreditSeconds;
                sequence.Tick(duration - sequence.Age - 0.05f);
                Frame();
            }
            CollectionAssert.AreEqual(new[] { Phase.Birth, Phase.Detail, Phase.Story, Phase.Credits }, phases);
            Assert.AreEqual(1, finished);
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void DetailDropsPreviousClickAndWaitsForFreshClickAfterFocus()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var requests = new RequestStatusManager();
            view.Play(requests, Phase.Birth, 1, 0, "1분", "50", "", false, "", "");
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            var next = (UnityEngine.UI.Button)typeof(EndingView).GetField("_continue", Flags).GetValue(view);
            void Frame() => typeof(EndingView).GetMethod("Advance", Flags).Invoke(view, new object[] { 0.016f, true });
            void Focus(bool active) => typeof(EndingView).GetMethod("OnApplicationFocus", Flags).Invoke(view, new object[] { active });

            sequence.Tick(6.99f);
            Frame();
            Frame();
            Assert.IsTrue(next.interactable);
            typeof(EndingView).GetMethod("Advance", Flags).Invoke(view, new object[] { 0.016f, false });
            Assert.IsFalse(next.interactable);
            Frame();
            Assert.IsTrue(next.interactable);
            next.onClick.Invoke();
            Focus(false);
            Assert.IsFalse(next.interactable);
            Focus(true);
            next.onClick.Invoke();
            Frame();
            Assert.IsFalse(sequence.Released);
            Frame();
            Assert.AreEqual(Phase.Detail, sequence.Current);
            Assert.IsTrue(next.interactable);
            next.onClick.Invoke();
            Frame();
            Assert.AreEqual(Phase.Story, sequence.Current);
            Assert.IsTrue(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(1920, false)]
    [TestCase(1440, false)]
    [TestCase(1920, true)]
    public void CreditsRemeasureBeforeFinishingAfterLayoutLoss(int width, bool waitForResult)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var viewport = (RectTransform)instance.transform.Find("Overlay/Credits");
            var body = (RectTransform)viewport.Find("Body");
            viewport.anchorMin = viewport.anchorMax = Vector2.zero;
            viewport.sizeDelta = new Vector2(width, 1080);
            var requests = new RequestStatusManager();
            int finished = 0;
            view.Finished += () => finished++;
            view.Play(requests, Phase.Credits, 1, 0, "1분", "100", "", "", "run", null, waitForResult);
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            void Frame() => typeof(EndingView).GetMethod("Advance", Flags).Invoke(view, new object[] { 0.1f, true });
            float duration = sequence.CreditSeconds;
            sequence.Tick(duration - 0.08f);
            viewport.sizeDelta = Vector2.zero;
            Frame();
            Assert.AreEqual(duration - 0.08f, sequence.Age);
            viewport.sizeDelta = new Vector2(width, 32);
            Frame();
            Assert.Greater(sequence.CreditSeconds, duration);
            Assert.Zero(finished);
            Assert.IsTrue(requests.IsInputLocked);
            sequence.Tick(sequence.CreditSeconds - sequence.Age - 0.05f);
            Frame();
            Frame();
            Assert.AreEqual(1, finished);
            Assert.AreEqual(body.rect.height + viewport.rect.height, body.anchoredPosition.y, 0.01f);
            Assert.AreEqual(waitForResult, requests.IsInputLocked);
            Assert.AreEqual(waitForResult, instance.transform.Find("Overlay").gameObject.activeSelf);
            Assert.IsFalse(viewport.gameObject.activeSelf);
            if (waitForResult)
            {
                // 결과 수신 시 EndingBinder가 호출한다. 늦은 프레임이 완료를 다시 보내면 안 된다.
                view.Stop();
                Frame();
                Assert.AreEqual(1, finished);
                Assert.IsFalse(instance.transform.Find("Overlay").gameObject.activeSelf);
            }
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [TestCase(Phase.Story, true)]
    [TestCase(Phase.Story, false)]
    [TestCase(Phase.Credits, true)]
    [TestCase(Phase.Credits, false)]
    public void RestoredPanelWaitsForBothFocusAndResume(Phase start, bool focusFirst)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var requests = new RequestStatusManager();
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Signal(string name, bool value) =>
                typeof(EndingView).GetMethod(name, Flags).Invoke(view, new object[] { value });
            bool Hidden() => (bool)typeof(EndingView).GetProperty("Hidden", Flags).GetValue(view);
            Signal("OnApplicationFocus", false);
            Signal("OnApplicationPause", true);
            view.Play(requests, start, 1, 0, "1분", "100", "", false, "", "");
            Signal(focusFirst ? "OnApplicationFocus" : "OnApplicationPause", focusFirst);
            Assert.IsTrue(Hidden());
            Assert.IsTrue(requests.IsInputLocked);
            Signal(focusFirst ? "OnApplicationPause" : "OnApplicationFocus", !focusFirst);
            Assert.IsFalse(Hidden());
            Assert.IsTrue(instance.transform.Find($"Overlay/{start}").gameObject.activeInHierarchy);
            view.Stop();
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    [Test]
    public void StorySuspendsBeforeFocusCallbackAndDropsOldFrameOnReplay()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var requests = new RequestStatusManager();
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Frame(bool focused) => typeof(EndingView).GetMethod("Advance", Flags)
                .Invoke(view, new object[] { 0.1f, focused });
            bool Hidden() => (bool)typeof(EndingView).GetProperty("Hidden", Flags).GetValue(view);
            int entered = 0;
            view.Entered += _ => entered++;
            view.Play(requests, Phase.Story, 1, 0, "1분", "100", "", false, "", "");
            Frame(false);
            Assert.IsTrue(Hidden());
            Frame(true);
            Assert.IsFalse(Hidden());
            Assert.AreEqual(1, entered);
            Frame(false);
            view.Stop();
            view.Play(requests, Phase.Story, 1, 0, "1분", "100", "", false, "", "");
            Assert.IsFalse(Hidden());
            Assert.AreEqual(2, entered);
            view.Stop();
            Assert.IsFalse(requests.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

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

    [TestCase("등록", false)]
    [TestCase("등록", true)]
    [TestCase("취소", true)]
    [TestCase("실패", true)]
    public void BirthOpensOneDetailAndWaitsForCodex(string outcome, bool away)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Ending.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<EndingView>();
            var phases = new System.Collections.Generic.List<Phase>();
            view.Entered += phases.Add;
            var requests = new RequestStatusManager();
            var done = new UniTaskCompletionSource();
            void Play() => view.Play(requests, Phase.Birth, 1, 0, "1분", "100", "", "", "run",
                id =>
                {
                    Assert.AreEqual("run", id);
                    return done.Task;
                });
            Play();
            Play();
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var sequence = (EndingSequence)typeof(EndingView).GetField("_sequence", Flags).GetValue(view);
            sequence.Tick(7);
            var show = typeof(EndingView).GetMethod("ShowPhase", Flags);
            show.Invoke(view, null);
            show.Invoke(view, null);
            sequence.ReadInput(true, true);
            Assert.AreEqual(Phase.Detail, sequence.Current);
            sequence.ReadInput(false, false);
            sequence.ReadInput(true, true);
            show.Invoke(view, null);
            show.Invoke(view, null);
            Assert.IsTrue(requests.IsInputLocked);
            CollectionAssert.AreEqual(new[] { Phase.Birth, Phase.Detail, Phase.Codex }, phases);
            var next = (UnityEngine.UI.Button)typeof(EndingView).GetField("_continue", Flags).GetValue(view);
            next.onClick.Invoke();
            Assert.IsFalse((bool)typeof(EndingView).GetField("_clicked", Flags).GetValue(view));
            Play();
            var overlay = instance.transform.Find("Overlay");
            Assert.IsTrue(overlay.Find("Blocker").gameObject.activeInHierarchy);
            Assert.IsTrue(overlay.Find("Music").gameObject.activeInHierarchy);
            Assert.IsFalse(overlay.Find("Story").gameObject.activeInHierarchy);
            void Focus(bool active) => typeof(EndingView).GetMethod("OnApplicationFocus", Flags).Invoke(view, new object[] { active });
            void Frame() => typeof(EndingView).GetMethod("Advance", Flags).Invoke(view, new object[] { 0.1f, true });
            if (away)
            {
                Focus(false);
            }
            switch (outcome)
            {
                case "취소":
                    done.TrySetCanceled();
                    break;
                case "실패":
                    UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "초심 도감 표시 실패. 엔딩을 계속합니다. (InvalidOperationException)");
                    done.TrySetException(new System.InvalidOperationException());
                    break;
                default:
                    done.TrySetResult();
                    break;
            }
            if (away)
            {
                Frame();
                Assert.Zero(sequence.Age);
                Focus(true);
            }
            Frame();
            Assert.Greater(sequence.Age, 0);
            Assert.IsTrue(overlay.Find("Story").gameObject.activeInHierarchy);
            CollectionAssert.AreEqual(new[] { Phase.Birth, Phase.Detail, Phase.Codex, Phase.Story }, phases);
            view.Stop();
            Assert.IsFalse(requests.IsInputLocked);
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
            var done = new UniTaskCompletionSource();
            int completions = 0;
            UniTask Complete(string runId)
            {
                completions++;
                return done.Task;
            }
            void Play(Phase phase) => view.Play(requests, phase, 1, 0, "1분", "100", "", "", "run", Complete);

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
                Assert.IsFalse(overlay.Find("Completion").gameObject.activeSelf);
                Assert.IsTrue(overlay.gameObject.activeSelf);
                Assert.AreEqual(1, completions);
            }

            typeof(EndingView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.IsFalse(requests.IsInputLocked);
            foreach (string name in new[] { "Birth", "Detail", "Completion", "Story", "Credits" })
            {
                Assert.IsFalse(overlay.Find(name).gameObject.activeSelf, name);
            }
            Play(Phase.Story);
            Play(Phase.Story);
            done.TrySetResult();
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
