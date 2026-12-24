using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class GameFeelTests
{
    [TestCase(GameFeelResult.Success, 360, 2)]
    [TestCase(GameFeelResult.Failure, 360, -2)]
    [TestCase(GameFeelResult.Success, 720, 4)]
    [TestCase(GameFeelResult.Failure, 720, -4)]
    [TestCase(GameFeelResult.Success, 1080, 6)]
    [TestCase(GameFeelResult.Failure, 1080, -6)]
    public void NormalContactKicksOnceAndRestoresOnChainAndCancel(GameFeelResult result, int height, int offsetY)
    {
        var root = new UnityEngine.GameObject("NormalHit", typeof(UnityEngine.RectTransform));
        try
        {
            var frame = (UnityEngine.RectTransform)root.transform;
            frame.sizeDelta = new UnityEngine.Vector2(height * 16 / 9, height);
            var rest = new UnityEngine.Vector2(12, 34);
            frame.anchoredPosition = rest;
            var view = root.AddComponent<GameFeelView>();
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GameFeelView).GetField("_frame", Flags).SetValue(view, frame);
            var feel = new GameFeelUseCase(new GameFeelManager());
            feel.BeginRun("run");
            view.Initialize(feel);
            void Advance(float delta) => typeof(GameFeelView).GetMethod("Advance", Flags)
                .Invoke(view, new object[] { delta, true });
            void Strike(string id)
            {
                var input = new GameFeelInput("run", id, result);
                Assert.IsTrue(feel.PlayAsync(input).GetAwaiter().GetResult());
                Advance(0.1f);
                Advance(0.033f);
                Assert.AreEqual(rest, frame.anchoredPosition);
                Advance(0.033f);
                Assert.AreEqual(rest + UnityEngine.Vector2.up * offsetY, frame.anchoredPosition);
                Assert.AreEqual(UnityEngine.Vector3.one, frame.localScale);
                Assert.IsFalse(feel.PlayAsync(input).GetAwaiter().GetResult());
            }
            Strike("first");
            Advance(0.045f);
            Assert.AreEqual(rest, frame.anchoredPosition);
            Strike("second");
            feel.Cancel();
            Assert.AreEqual(rest, frame.anchoredPosition);
            Strike("third");
            feel.EndRun();
            Advance(0.1f);
            Assert.AreEqual(rest, frame.anchoredPosition);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase("OnApplicationFocus", false)]
    [TestCase("OnApplicationPause", true)]
    public void HidingGreatSuccessRestoresPoseWithoutRepeatingRequest(string signal, bool hidden)
    {
        var root = new UnityEngine.GameObject("GreatSuccess", typeof(UnityEngine.RectTransform));
        try
        {
            var frame = (UnityEngine.RectTransform)root.transform;
            var flash = root.AddComponent<UnityEngine.CanvasGroup>();
            var hit = root.AddComponent<UnityEngine.Animator>();
            var view = root.AddComponent<GameFeelView>();
            flash.alpha = 0.12f;
            hit.speed = 1.25f;
            var scale = frame.localScale;
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            void Bind(string name, object value) => typeof(GameFeelView).GetField(name, Flags).SetValue(view, value);
            void Call(string name, params object[] args) => typeof(GameFeelView).GetMethod(name, Flags).Invoke(view, args);
            void AssertRestored()
            {
                Assert.AreEqual(scale, frame.localScale);
                Assert.AreEqual(0.12f, flash.alpha, 0.0001f);
                Assert.AreEqual(1.25f, hit.speed);
            }
            Bind("_frame", frame);
            Bind("_flash", flash);
            Bind("_hit", hit);
            var feel = new GameFeelUseCase(new GameFeelManager());
            feel.BeginRun("run");
            view.Initialize(feel);
            var input = new GameFeelInput("run", "hit", GameFeelResult.GreatSuccess, GameFeelEvent.Growth);
            Assert.IsTrue(feel.PlayAsync(input).GetAwaiter().GetResult());
            Call("Advance", 0.1f, true);
            Call("Advance", 0.05f, true);
            Assert.Greater(frame.localScale.x, scale.x);
            Assert.Greater(flash.alpha, 0.12f);
            Assert.Zero(hit.speed);
            Call(signal, hidden);
            AssertRestored();
            // 가려진 동안 다음 화면이 잡은 기준값을 두 번째 이탈 신호가 덮지 않는다.
            scale = UnityEngine.Vector3.one * 2;
            frame.localScale = scale;
            var position = new UnityEngine.Vector2(12, 34);
            frame.anchoredPosition = position;
            hit.speed = 0.75f;
            Call(signal, hidden);
            Assert.AreEqual(position, frame.anchoredPosition);
            Assert.AreEqual(scale, frame.localScale);
            Assert.AreEqual(0.75f, hit.speed);
            Call(signal, !hidden);
            Call("Advance", 10f, true);
            Assert.Zero(hit.speed);
            Assert.Greater(flash.alpha, 0.12f);
            Assert.IsFalse(feel.PlayAsync(input).GetAwaiter().GetResult());
            Call("Advance", 0.05f, true);
            Assert.AreEqual(0.75f, hit.speed);
            hit.speed = 1.25f;
            feel.EndRun();
            Assert.AreEqual(position, frame.anchoredPosition);
            AssertRestored();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void InterruptedChainLeavesNextScreenUntouched(bool lateHit, bool frameOnly)
    {
        var root = new UnityEngine.GameObject("Chain", typeof(UnityEngine.RectTransform));
        try
        {
            var frame = (UnityEngine.RectTransform)root.transform;
            var flash = root.AddComponent<UnityEngine.CanvasGroup>();
            var view = root.AddComponent<GameFeelView>();
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GameFeelView).GetField("_frame", Flags).SetValue(view, frame);
            typeof(GameFeelView).GetField("_flash", Flags).SetValue(view, flash);
            void Call(string name, params object[] args) => typeof(GameFeelView).GetMethod(name, Flags).Invoke(view, args);
            void Strike(string id) => Call("Play", new GameFeelPlan(new GameFeelInput("run", id, GameFeelResult.GreatSuccess)));
            flash.alpha = 0;
            Strike("first");
            Call("Advance", 0.1f, true);
            Call("Advance", 0.1f, true);
            Strike("second");
            Call("Advance", 0.1f, true);
            Call("Advance", 0.05f, true);
            Assert.Greater(flash.alpha, 0);
            if (frameOnly)
            {
                Call("Advance", 0.05f, false);
            }
            else
            {
                Call("OnApplicationFocus", false);
            }
            Assert.Zero(flash.alpha);
            var rest = new UnityEngine.Vector2(12, 34);
            frame.anchoredPosition = rest;
            flash.alpha = 0.25f;
            if (lateHit)
            {
                Strike("late");
            }
            if (!frameOnly)
            {
                Call("OnApplicationFocus", true);
            }
            for (int i = 0; i < 5; i++)
            {
                Call("Advance", 0.05f, true);
                Assert.AreEqual(rest, frame.anchoredPosition);
                Assert.AreEqual(0.25f, flash.alpha);
            }
            Strike("fresh");
            Call("Advance", 0.1f, true);
            Call("Advance", 0.05f, true);
            Assert.Greater(flash.alpha, 0.25f);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FinalZoomResumesOnlyAfterBothSignals(bool focusFirst)
    {
        var root = new UnityEngine.GameObject("FinalZoom", typeof(UnityEngine.RectTransform));
        try
        {
            var frame = (UnityEngine.RectTransform)root.transform;
            var scale = UnityEngine.Vector3.one * 2;
            frame.localScale = scale;
            var view = root.AddComponent<GameFeelView>();
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GameFeelView).GetField("_frame", Flags).SetValue(view, frame);
            void Call(string name, params object[] args) => typeof(GameFeelView).GetMethod(name, Flags).Invoke(view, args);
            void Frame() => Call("Advance", 0.1f, true);
            Call("Play", new GameFeelPlan(new GameFeelInput("run", "hit", GameFeelResult.Success, GameFeelEvent.Final)));
            // 편집 모드의 초기 포커스 상태와 무관하게 0.8초까지 진행한다.
            var clock = (FinalImpactClock)typeof(GameFeelView).GetField("_finalClock", Flags).GetValue(view);
            clock.Advance(0, true);
            for (int i = 0; i < 8; i++)
            {
                Frame();
            }
            var zoom = frame.localScale;
            Assert.Greater(zoom.x, scale.x);
            Call("OnApplicationFocus", false);
            Call("OnApplicationPause", true);
            Call("Play", new GameFeelPlan(new GameFeelInput("run", "late", GameFeelResult.GreatSuccess)));
            Call("Play", new GameFeelPlan(new GameFeelInput("run", "retry", GameFeelResult.Destroyed, GameFeelEvent.Final)));
            Assert.AreSame(clock, typeof(GameFeelView).GetField("_finalClock", Flags).GetValue(view));
            Call(focusFirst ? "OnApplicationFocus" : "OnApplicationPause", focusFirst);
            Frame();
            Frame();
            Assert.AreEqual(scale, frame.localScale);
            Assert.AreEqual(0.8f, clock.Age, 0.0001f);
            Call(focusFirst ? "OnApplicationPause" : "OnApplicationFocus", !focusFirst);
            Frame();
            Assert.AreEqual(zoom, frame.localScale);
            Assert.AreEqual(0.8f, clock.Age, 0.0001f);
            Frame();
            Frame();
            Assert.AreEqual(scale, frame.localScale);
            Assert.AreEqual(1f, clock.Age, 0.0001f);
            Call("Play", new GameFeelPlan(new GameFeelInput("run", "next", GameFeelResult.GreatSuccess)));
            Frame();
            Frame();
            Assert.Greater(frame.localScale.x, scale.x);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DisabledPlayerDoesNotCancelNextRunWhenDestroyed()
    {
        var root = new UnityEngine.GameObject("GameFeel");
        try
        {
            var view = root.AddComponent<GameFeelView>();
            var feel = new GameFeelUseCase(new GameFeelManager());
            feel.BeginRun("first");
            int cancellations = 0;
            feel.Cancelled += () => cancellations++;
            view.Initialize(feel);
            view.Initialize(feel);
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            void Invoke(string name) => typeof(GameFeelView).GetMethod(name, Flags).Invoke(view, null);
            Invoke("OnDisable");
            Assert.AreEqual(1, cancellations);
            Invoke("OnEnable");
            Invoke("OnEnable");
            Invoke("OnDisable");
            Assert.AreEqual(2, cancellations);
            feel.BeginRun("second");
            Invoke("OnDestroy");
            Assert.AreEqual(3, cancellations);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void OnlyConfirmedCurrentRequestIsConsumedOnce()
    {
        var manager = new GameFeelManager();
        manager.BeginRun("a");
        Assert.IsNull(manager.Register(new GameFeelInput("a", "hit", confirmed: false)));
        Assert.IsNull(manager.Register(new GameFeelInput("a", "hit", restored: true)));
        Assert.IsNull(manager.Register(new GameFeelInput("a", "")));
        var input = new GameFeelInput("a", "hit");
        Assert.IsNotNull(manager.Register(input));
        manager.BeginRun("a");
        Assert.IsNull(manager.Register(input));
        manager.BeginRun("b");
        Assert.IsNull(manager.Register(input));
        Assert.IsNotNull(manager.Register(new GameFeelInput("b", "hit")));
    }

    [Test]
    public void OneGreatSuccessKeepsAllSlotsAndNotifications()
    {
        var slots = new[]
        {
            new GameFeelSlot(GameFeelSlotKind.Buff, 2, "B01"),
            new GameFeelSlot(GameFeelSlotKind.Protection, 0, "R11"),
            new GameFeelSlot(GameFeelSlotKind.Buff, 1, "B03")
        };
        var flags = GameFeelEvent.Combo | GameFeelEvent.Growth | GameFeelEvent.Record | GameFeelEvent.Guaranteed;
        var input = new GameFeelInput("a", "hit", GameFeelResult.GreatSuccess, flags, slots, combo: 50);
        var plan = new GameFeelPlan(input);
        slots[1] = default;
        Assert.AreEqual(GameFeelFocus.GreatSuccess, plan.Focus);
        Assert.IsTrue(plan.Zoom);
        Assert.IsTrue(plan.Flash);
        Assert.AreEqual("SE04", plan.SoundKey);
        Assert.AreEqual(3, plan.Input.Slots.Count);
        Assert.AreEqual("R11", plan.Input.Slots[0].Id);
        Assert.AreEqual("B01", plan.Input.Slots[1].Id);
        Assert.AreEqual("B03", plan.Input.Slots[2].Id);
        CollectionAssert.AreEqual(new[] { GameFeelEvent.Combo, GameFeelEvent.Growth, GameFeelEvent.Record },
            plan.FollowUps);
    }

    [TestCase(GameFeelResult.Success, 2, true)]
    [TestCase(GameFeelResult.Failure, 2, true)]
    [TestCase(GameFeelResult.Slip, 2, true)]
    [TestCase(GameFeelResult.GreatFailure, 2, false)]
    [TestCase(GameFeelResult.GreatSuccess, 3, false)]
    [TestCase(GameFeelResult.Destroyed, 4, false)]
    public void 일반_타격은_보이되_대성공보다_약하게_흔들린다(GameFeelResult result, int pixels, bool recoil)
    {
        var plan = new GameFeelPlan(new GameFeelInput("run", "hit", result));
        Assert.AreEqual(pixels, plan.ShakePixels);
        Assert.AreEqual(recoil, plan.Recoil);
    }

    [TestCase(GameFeelResult.Success)]
    [TestCase(GameFeelResult.Protected)]
    [TestCase(GameFeelResult.Destroyed)]
    public void FinalStrikeDoesNotRevealResult(GameFeelResult result)
    {
        var plan = new GameFeelPlan(new GameFeelInput("a", "hit", result, GameFeelEvent.Final));
        Assert.AreEqual(GameFeelFocus.Final, plan.Focus);
        Assert.AreEqual("SE29", plan.SoundKey);
        Assert.IsTrue(plan.Zoom);
        Assert.IsFalse(plan.Flash);
        Assert.AreEqual(4, plan.ShakePixels);
        Assert.AreEqual(0.12f, plan.ShakeSeconds, 0.0001f);
    }

    [Test]
    public void FinalClockExcludesHiddenTimeAndFirstFrameBack()
    {
        var clock = new FinalImpactClock();
        for (int i = 0; i < 9; i++)
        {
            clock.Advance(0.1f, true);
        }
        clock.Advance(20, false);
        clock.Advance(10, true);
        Assert.Less(clock.Age, FinalImpactClock.StrikeSeconds);
        clock.Suspend();
        clock.Advance(0.1f, true);
        Assert.Less(clock.Age, FinalImpactClock.StrikeSeconds);
        clock.Advance(0.1f, true);
        Assert.AreEqual(FinalImpactClock.StrikeSeconds, clock.Age);
    }

    [Test]
    public void ReplacementSuppressesBlessingAndFullCodexReplacesCategory()
    {
        var flags = GameFeelEvent.Blessing | GameFeelEvent.FullCodex | GameFeelEvent.Category;
        var replaced = new GameFeelPlan(new GameFeelInput("a", "hit", GameFeelResult.Replaced, flags));
        Assert.AreEqual("SE08", replaced.SoundKey);
        CollectionAssert.AreEqual(new[] { GameFeelEvent.FullCodex }, replaced.FollowUps);
        var destroyed = new GameFeelPlan(new GameFeelInput("a", "hit", GameFeelResult.Destroyed, flags));
        CollectionAssert.AreEqual(new[] { GameFeelEvent.Blessing, GameFeelEvent.FullCodex }, destroyed.FollowUps);
    }

    [TestCase(true, true, 10, false, true)]
    [TestCase(false, true, 10, false, true)]
    [TestCase(true, false, 10, false, false)]
    [TestCase(true, true, 9, false, false)]
    [TestCase(true, true, 10, true, false)]
    public void FinalHitTailSurvivesOnlyCompletedClear(bool record, bool leave, int frames, bool interrupted, bool expected)
    {
        var root = new UnityEngine.GameObject("FinalHitTail");
        try
        {
            var view = root.AddComponent<GameFeelView>();
            var feel = new GameFeelUseCase(new GameFeelManager());
            feel.BeginRun("final");
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var keep = typeof(GameFeelView).GetMethod("KeepClearAudio", Flags);
            bool? retained = null;
            // 화면이 종료 신호를 처리하기 직전의 판단을 확인한다. EditMode에서는 실제 재생 시간을 재지 않는다.
            feel.Cancelled += () => retained = (bool)keep.Invoke(view, null);
            view.Initialize(feel);
            var events = GameFeelEvent.Final | GameFeelEvent.Birth;
            if (record)
            {
                events |= GameFeelEvent.Record;
            }
            var input = new GameFeelInput("final", "hit", GameFeelResult.Success, events);
            Assert.IsTrue(feel.PlayAsync(input).GetAwaiter().GetResult());
            var advance = typeof(GameFeelView).GetMethod("Advance", Flags);
            advance.Invoke(view, new object[] { 0f, true });
            for (int i = 0; i < frames; i++)
            {
                advance.Invoke(view, new object[] { 0.1f, true });
            }
            if (interrupted)
            {
                typeof(GameFeelView).GetMethod("OnApplicationFocus", Flags).Invoke(view, new object[] { false });
                typeof(GameFeelView).GetMethod("OnApplicationPause", Flags).Invoke(view, new object[] { true });
            }
            if (leave)
            {
                feel.EndRun();
            }
            else
            {
                feel.Cancel();
            }
            Assert.AreEqual(expected, retained);
            feel.BeginRun("next");
            Assert.AreEqual(false, retained);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void PendingRecordWaitsForVisibleTimeAndCannotCrossRuns()
    {
        var root = new UnityEngine.GameObject("PendingRecord");
        var clip = UnityEngine.AudioClip.Create("Record", 480, 1, 48000, false);
        try
        {
            var view = root.AddComponent<GameFeelView>();
            var feel = new GameFeelUseCase(new GameFeelManager());
            view.Initialize(feel);
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GameFeelView).GetField("_record", Flags).SetValue(view, clip);
            var advance = typeof(GameFeelView).GetMethod("Advance", Flags);
            var source = typeof(GameFeelView).GetField("_recordSource", Flags);
            void Frame(bool visible) => advance.Invoke(view, new object[] { 0.1f, visible });
            void Strike(string run, GameFeelEvent events)
            {
                var input = new GameFeelInput(run, "hit", GameFeelResult.Success, events);
                Assert.IsTrue(feel.PlayAsync(input).GetAwaiter().GetResult());
            }

            feel.BeginRun("first");
            Strike("first", GameFeelEvent.Record);
            Frame(true);
            Frame(true);
            Frame(false);
            Frame(false);
            Assert.IsNull(source.GetValue(view));
            feel.EndRun();
            feel.BeginRun("next");
            Strike("next", GameFeelEvent.None);
            for (int i = 0; i < 4; i++)
            {
                Frame(true);
            }
            Assert.IsNull(source.GetValue(view));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(clip);
        }
    }

    [Test]
    public void ScreenCancellationRejectsLateCompletionWithoutReplaying()
    {
        var feel = new GameFeelUseCase(new GameFeelManager());
        feel.BeginRun("a");
        var pending = new UniTaskCompletionSource();
        int count = 0;
        feel.Requested += plan => count++;
        feel.Required += (plan, token) => pending.Task;
        var input = new GameFeelInput("a", "hit", GameFeelResult.Success);
        var task = feel.PlayAsync(input);
        Assert.AreEqual(UniTaskStatus.Pending, task.Status);
        feel.Cancel();
        pending.TrySetResult();
        Assert.Catch<OperationCanceledException>(() => task.GetAwaiter().GetResult());
        Assert.IsFalse(feel.PlayAsync(input).GetAwaiter().GetResult());
        Assert.AreEqual(1, count);
        feel.EndRun();
        Assert.IsFalse(feel.PlayAsync(input).GetAwaiter().GetResult());
    }
}
