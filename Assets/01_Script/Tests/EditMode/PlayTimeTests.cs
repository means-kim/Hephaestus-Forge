using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class PlayTimeTests
{
    private double _nowMs;
    private RequestStatusManager _status;
    private BuffManager _buffs;
    private RunManager _runManager;
    private FakeRunRepository _runs;
    private FakePlayStateRepository _saves;
    private PlayTimeManager _playTime;
    private TutorialManager _tutorial;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 1000;
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        _status = new RequestStatusManager();
        _buffs = new BuffManager(_status, new BuffTimer(() => _nowMs));
        var equipment = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        var shop = new ShopManager(null, masterData, _status, currency, relics, synergy, _buffs);
        var runState = new RunStateManager(currency, equipment, relics, synergy, _buffs, shop);
        var sell = new SellManager(null, masterData, _status, currency, equipment, relics, _buffs, shop, runState);
        var runVersion = new RunVersion();
        var requests = new GameRequestManager(null, null, null, runVersion);
        var enhance = new EnhanceManager(
            null, masterData, requests, _status, currency, equipment, _buffs, sell, runState, () => _nowMs);
        _runs = new FakeRunRepository { BalanceVersionId = masterData.Rules.VersionId };
        _runManager = new RunManager(_runs, runVersion, masterData, requests, _status, _buffs, enhance, runState);
        _saves = new FakePlayStateRepository();
        _tutorial = new TutorialManager(_buffs);
        _runManager.Left += _tutorial.Leave;
        _playTime = new PlayTimeManager(_saves, _runManager, _buffs, _status, new PausableClock(() => _nowMs), _tutorial);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 종료_직전_시간은_포커스_이탈과_겹쳐도_한_번만_추가_저장한다(bool loseFocus)
    {
        Enter(0, 0);
        var root = new UnityEngine.GameObject("PlayTime");
        try
        {
            var binder = root.AddComponent<PlayTimeBinder>();
            void Notify(string name, params object[] args) => typeof(PlayTimeBinder)
                .GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(binder, args);
            var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
            binder.Initialize(new TrackPlayTimeUseCase(_playTime, pause));
            _nowMs += 5000;
            Notify("Update");
            _nowMs += 4000;
            Notify("Update");
            if (loseFocus)
            {
                Notify("OnApplicationFocus", false);
            }
            Notify("OnApplicationQuit");
            Assert.AreEqual(2, _saves.Sent.Count);
            Assert.AreEqual(5000, _saves.Sent[0].PlayTime.ElapsedMs);
            Assert.AreEqual(9000, _saves.Sent[1].PlayTime.ElapsedMs);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // FLW-61의 모의 평균 4.68분과 목표 범위 양끝. 목표 시간은 종료 조건이나 저장 상한이 아니다.
    [TestCase(280800)]
    [TestCase(600000)]
    [TestCase(1200000)]
    [TestCase(1200001)]
    public void 회차_시간_목표와_무관하게_실제_누계를_저장하고_진행한다(int elapsedMs)
    {
        Enter(0, 0);
        using (_playTime.PauseBuffs())
        {
            _nowMs += 5000;
        }
        _nowMs += elapsedMs - 5000;
        _playTime.SaveIfDue();

        Assert.AreEqual(1, _saves.Sent.Count);
        var saved = _saves.Sent[0];
        Assert.AreEqual(elapsedMs, saved.PlayTime.ElapsedMs);
        Assert.AreEqual(elapsedMs - 5000, saved.PlayTime.ActiveMs);
        Assert.IsFalse(saved.Suspend);
        Assert.IsTrue(_runManager.IsPlaying);
        _nowMs += 1;
        AssertTime(saved.PlayTime.ElapsedMs + 1, saved.PlayTime.ActiveMs + 1);
    }

    [Test]
    public void 저장된_시간에서_이어_재고_회차_밖의_시간은_빼며_다시_들어가면_새_저장값을_쓴다()
    {
        _nowMs += 9000;
        Enter(20000, 8000);
        _nowMs += 3000;
        AssertTime(23000, 11000);

        _runManager.Leave();
        _nowMs += 60000;
        Enter(23000, 11000);
        _nowMs += 1000;
        AssertTime(24000, 12000);
    }

    [Test]
    public void 메뉴와_연출은_전체_시간에만_더한다()
    {
        Enter(0, 0);
        _nowMs += 10000;
        using (_buffs.PauseTimer())
        {
            _nowMs += 3000;
            using (_buffs.PauseTimer())
            {
                _nowMs += 2000;
            }

            _nowMs += 1000;
        }

        _nowMs += 500;
        AssertTime(16500, 10500);
    }

    // 확정본 §8: 응답 대기 2초, 골드 부족 안내 3초, 확인 팝업 1초는 전체 5초다.
    [Test]
    public void 응답_대기는_최초_1초까지만_전체_시간에_더한다()
    {
        Enter(0, 0);
        _status.Begin();
        _nowMs += 1000;
        NotifyStatus(RequestStatus.Delayed);
        _nowMs += 1000;
        _status.End();
        using (_buffs.PauseTimer())
        {
            _nowMs += 4000;
        }

        AssertTime(5000, 0);
    }

    [Test]
    public void 자리를_비우면_모두_멈추고_한_번_저장하며_메뉴의_정지는_남긴다()
    {
        Enter(0, 0);
        _nowMs += 2000;
        using IDisposable menu = _buffs.PauseTimer();
        _playTime.SetAway(true);
        _playTime.SetAway(true);
        _nowMs += 30000;
        _playTime.SaveIfDue();
        _playTime.SetAway(false);
        _nowMs += 1000;

        AssertTime(3000, 2000);
        Assert.That(_buffs.IsTimerPaused, Is.True);
        Assert.That(_saves.Sent.Count, Is.EqualTo(1));
        Assert.That(_saves.Sent[0].PlayTime.ElapsedMs, Is.EqualTo(2000));
        Assert.IsFalse(Payload(0).TryGetProperty("suspend", out _));
    }

    [Test]
    public void 오초마다_한_번만_누계를_보내고_실패해도_다음_누계로_대신한다()
    {
        _nowMs += 9000;
        _playTime.SaveIfDue();
        Enter(1000, 0);
        _nowMs += 4999;
        _playTime.SaveIfDue();
        Assert.That(_saves.Sent, Is.Empty);

        _saves.IsSaved = false;
        _nowMs += 1;
        _playTime.SaveIfDue();
        _playTime.SaveIfDue();
        _nowMs += 5000;
        _playTime.SaveIfDue();

        Assert.That(_saves.Sent.Count, Is.EqualTo(2));
        Assert.That(_saves.Sent[1].PlayTime.ElapsedMs, Is.EqualTo(11000));
        Assert.That(_saves.Sent[1].BuffTimer, Is.Null);
    }

    [Test]
    public void 주기_저장과_동시_이탈은_성공한_동일_본문만_생략한다(
        [Values] bool delayed, [Values] bool success, [Values] bool changed)
    {
        Enter(0, 0);
        _saves.IsSaved = success;
        var reply = _saves.Pending = delayed ? new UniTaskCompletionSource<bool>() : null;
        _nowMs += 5000;
        _playTime.SaveIfDue();
        if (changed)
        {
            _tutorial.Load(new TutorialHistoryDto { Completed = new[] { "T01" } });
            _tutorial.Observe(TutorialTrigger.Ether, 0);
        }
        _playTime.SetAway(true);
        _saves.Pending = null;
        reply?.TrySetResult(success);
        Assert.AreEqual(success && !changed ? 1 : 2, _saves.Sent.Count);
        _playTime.SetAway(false);
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.AreEqual(10000, _saves.Sent[^1].PlayTime.ElapsedMs);
    }

    [Test]
    public void 바인더의_동시_포커스와_일시정지가_같은_저장을_반복하지_않는다([Values] bool delayed)
    {
        Enter(0, 0);
        var root = new UnityEngine.GameObject("PlayTime");
        try
        {
            var binder = root.AddComponent<PlayTimeBinder>();
            void Notify(string name, params object[] args) => typeof(PlayTimeBinder)
                .GetMethod(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(binder, args);
            var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
            binder.Initialize(new TrackPlayTimeUseCase(_playTime, pause));
            var reply = _saves.Pending = delayed ? new UniTaskCompletionSource<bool>() : null;
            _nowMs += 5000;
            Notify("Update");
            Notify("OnApplicationFocus", false);
            Notify("OnApplicationPause", true);
            _nowMs += 14000;
            Notify("OnApplicationPause", false);
            Notify("OnApplicationFocus", true);
            _saves.Pending = null;
            reply?.TrySetResult(true);
            pause.Continue();
            _nowMs += 4999;
            Notify("Update");
            Assert.AreEqual(1, _saves.Sent.Count);
            _nowMs++;
            Notify("Update");
            Assert.AreEqual(2, _saves.Sent.Count);
            Assert.AreEqual(10000, _saves.Sent[1].PlayTime.ElapsedMs);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 보내는_동안에는_겹쳐_보내지_않고_직접_저장하면_끝난_뒤_최신_값을_보낸다()
    {
        Enter(0, 0);
        _saves.Pending = new UniTaskCompletionSource<bool>();
        UniTaskCompletionSource<bool> first = _saves.Pending;
        _nowMs += 5000;
        _playTime.SaveIfDue();
        _nowMs += 5000;
        _playTime.SaveIfDue();
        UniTask<bool> last = _playTime.SaveAsync();
        Assert.That(_saves.Sent.Count, Is.EqualTo(1));

        _saves.Pending = null;
        first.TrySetResult(true);
        Assert.That(last.GetAwaiter().GetResult(), Is.True);
        Assert.That(_saves.Sent.Count, Is.EqualTo(2));
        Assert.That(_saves.Sent[1].PlayTime.ElapsedMs, Is.EqualTo(10000));
    }

    [Test]
    public void EscapeConsumesOneLayerAndDoesNotResumeAnUnderlyingMenu()
    {
        Enter(0, 0);
        int layer = 0;
        bool Dismiss(int index)
        {
            if (index != layer)
            {
                return false;
            }
            layer++;
            return true;
        }
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => Dismiss(3));
        var actions = new PauseRunUseCase(pause, () => Dismiss(0), () => Dismiss(1), () => Dismiss(2));
        for (int i = 1; i <= 4; i++)
        {
            actions.Escape();
            Assert.AreEqual(i, layer);
            Assert.AreEqual(PauseState.Playing, actions.State);
        }
        using var menu = _buffs.PauseTimer();
        actions.Escape();
        Assert.IsTrue(_status.IsInputLocked);
        _nowMs += 4000;
        actions.Escape();
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);
        AssertTime(0, 0);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ReturningTabWithOpenBookWaitsOnlyForOtherLocks(bool leave)
    {
        Enter(0, 0);
        var book = new CodexManager(null, null, _buffs, _status, null);
        book.Resume(new CodexStateDto
        {
            Entries = Array.Empty<CodexEntryDto>(),
            Growth = new CodexGrowthDto { Target = 55 },
            LastCategory = "synergy"
        });
        var open = new OpenCodexUseCase(book);
        Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        var actions = new PauseRunUseCase(pause, () => false, () => false, () => false);
        actions.Changed += () => open.SyncPause(actions.State != PauseState.Playing, actions.Available);
        using (_status.LockInput())
        {
            pause.SetAway(true);
            pause.SetAway(false);
            Assert.AreEqual(PauseState.Waiting, actions.State);
        }
        pause.Refresh();
        Assert.AreEqual(PauseState.Paused, actions.State);
        Assert.IsTrue(open.IsOpen);
        Assert.IsTrue(open.ReadingSuspended);
        if (leave)
        {
            actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
            Assert.IsFalse(open.IsOpen);
            Enter(0, 0);
        }
        else
        {
            actions.Continue();
            Assert.IsTrue(open.IsOpen);
            Assert.IsFalse(open.ReadingSuspended);
            Assert.AreEqual("synergy", open.LastCategory);
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsTrue(_buffs.IsTimerPaused);
            open.Close();
        }
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void ReturningTabWaitsForRequestAndAnimationThenRequiresContinue()
    {
        Enter(0, 0);
        int cancellations = 0;
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => ++cancellations == 1);
        var track = new TrackPlayTimeUseCase(_playTime, pause);
        _status.Begin();
        track.SetAway(true);
        track.SetAway(true);
        _nowMs += 5000;
        track.SetAway(false);
        pause.Continue();
        Assert.AreEqual(PauseState.Waiting, pause.State);
        using (_status.LockInput())
        {
            _status.End();
            track.Refresh();
            Assert.AreEqual(PauseState.Waiting, pause.State);
        }
        track.Refresh();
        Assert.AreEqual(PauseState.Paused, pause.State);
        Assert.AreEqual(1, cancellations);
        Assert.AreEqual(1, _saves.Sent.Count);
        Assert.IsFalse(Payload(0).TryGetProperty("suspend", out _));
        _nowMs += 2000;
        pause.Continue();
        _nowMs += 500;
        AssertTime(500, 500);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TitleNeedsConfirmedSaveOrExplicitLossConsent(bool retry)
    {
        Enter(0, 0);
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        pause.Pause();
        var reply = _saves.Pending = new UniTaskCompletionSource<bool>();
        var pending = pause.SaveAndLeaveAsync();
        pause.SaveAndLeaveAsync().GetAwaiter().GetResult();
        pause.Continue();
        Assert.IsTrue(_runManager.IsPlaying);
        Assert.AreEqual(1, _saves.Sent.Count);
        _saves.Pending = null;
        reply.TrySetResult(false);
        pending.GetAwaiter().GetResult();
        Assert.AreEqual(PauseState.Failed, pause.State);
        pause.AcceptLoss();
        Assert.IsTrue(_runManager.IsPlaying);
        pause.WarnLoss();
        pause.CancelLoss();
        if (retry)
        {
            pause.SaveAndLeaveAsync().GetAwaiter().GetResult();
        }
        else
        {
            pause.WarnLoss();
            pause.AcceptLoss();
        }
        Assert.AreEqual(retry ? 2 : 1, _saves.Sent.Count);
        for (int i = 0; i < _saves.Sent.Count; i++)
        {
            Assert.AreEqual(JsonValueKind.True, Payload(i).GetProperty("suspend").ValueKind);
        }
        Assert.IsFalse(_runManager.IsPlaying);
        Enter(0, 0);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void OnlyTitleSaveIncludesSuspendWhenPeriodicSaveIsInFlight()
    {
        Enter(0, 0);
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        var reply = _saves.Pending = new UniTaskCompletionSource<bool>();
        _nowMs += 5000;
        _playTime.SaveIfDue();
        pause.Pause();
        var leaving = pause.SaveAndLeaveAsync();
        Assert.AreEqual(1, _saves.Sent.Count);
        Assert.IsFalse(Payload(0).TryGetProperty("suspend", out _));
        _saves.Pending = null;
        reply.TrySetResult(true);
        leaving.GetAwaiter().GetResult();
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.AreEqual(JsonValueKind.True, Payload(1).GetProperty("suspend").ValueKind);
        Assert.AreEqual(Payload(0).GetProperty("play_time").GetRawText(), Payload(1).GetProperty("play_time").GetRawText());
        Assert.IsFalse(_runManager.IsPlaying);

        Enter(0, 0);
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.IsFalse(Payload(2).TryGetProperty("suspend", out _));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void QueuedTitleSaveCannotSuspendResumedRun(bool oldSuccess)
    {
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        Enter(0, 0);
        _tutorial.Load(new TutorialHistoryDto { Completed = new[] { "T01" } });
        _tutorial.Observe(TutorialTrigger.Storage, 0);
        var previous = _saves.Pending = new UniTaskCompletionSource<bool>();
        _nowMs += 5000;
        _playTime.SaveIfDue();
        pause.Pause();
        var title = pause.SaveAndLeaveAsync();
        Assert.AreEqual(1, _saves.Sent.Count);
        _runManager.Leave();
        Assert.AreEqual(UniTaskStatus.Succeeded, title.Status);
        title.GetAwaiter().GetResult();
        Enter(1500, 100);
        _tutorial.Load(new TutorialHistoryDto { Completed = new[] { "T01" } });
        _tutorial.Observe(TutorialTrigger.Ether, 0);
        _saves.Pending = null;
        previous.TrySetResult(oldSuccess);
        Assert.AreEqual(1, _saves.Sent.Count);
        Assert.AreEqual(PauseState.Playing, pause.State);
        Assert.IsTrue(_runManager.IsPlaying);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        CollectionAssert.AreEqual(new[] { "T07" }, _tutorial.Changes(out _).Pending);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LateTitleReplyCannotBlockOrReleaseNextSave(bool oldSuccess)
    {
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        Enter(0, 0);
        var previous = _saves.Pending = new UniTaskCompletionSource<bool>();
        pause.Pause();
        var oldTitle = pause.SaveAndLeaveAsync();
        _runManager.Leave();
        Enter(20, 10);
        _tutorial.Load(new TutorialHistoryDto { Completed = new[] { "T01" } });
        _tutorial.Observe(TutorialTrigger.Growth, 0);
        var current = _saves.Pending = new UniTaskCompletionSource<bool>();
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.IsFalse(_saves.Sent[1].Suspend);
        previous.TrySetResult(oldSuccess);
        oldTitle.GetAwaiter().GetResult();
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.AreEqual(2, _saves.Sent.Count);
        CollectionAssert.AreEqual(new[] { "T03" }, _tutorial.Changes(out _).Pending);
        current.TrySetResult(true);
        Assert.IsNull(_tutorial.Changes(out _));
        Assert.IsTrue(_runManager.IsPlaying);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    private JsonElement Payload(int index)
    {
        return new RpcRequestDto("request", "run", "session", null, _saves.Sent[index]).Payload;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void SceneEndReleasesPauseAndIgnoresPendingTitleSave(bool success)
    {
        Enter(0, 0);
        var pause = new PauseRunManager(_runManager, _status, _playTime, () => false);
        var actions = new PauseRunUseCase(pause, null, null, null);
        actions.Pause();
        var reply = _saves.Pending = new UniTaskCompletionSource<bool>();
        var pending = actions.SaveAndLeaveAsync();
        Assert.AreEqual(PauseState.Saving, actions.State);
        Assert.IsTrue(_status.IsInputLocked);
        using (_status.LockInput())
        {
            actions.EndScene();
            Assert.IsTrue(_status.IsInputLocked);
        }
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        reply.TrySetResult(success);
        pending.GetAwaiter().GetResult();
        Assert.IsTrue(_runManager.IsPlaying);
        Assert.AreEqual(PauseState.Playing, actions.State);
    }

    private void Enter(long elapsedMs, long activeMs)
    {
        _runs.ElapsedMs = elapsedMs;
        _runs.ActiveMs = activeMs;
        _runManager.ResumeAsync().GetAwaiter().GetResult();
    }

    // 실제로는 1초 뒤에 비동기로 바뀌는 상태를 바로 만든다.
    private void NotifyStatus(RequestStatus status)
    {
        typeof(RequestStatusManager)
            .GetMethod("Set", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(_status, new object[] { status });
    }

    private void AssertTime(long elapsedMs, long activeMs)
    {
        PlayTimeDto current = _playTime.Current;
        Assert.That(current.ElapsedMs, Is.EqualTo(elapsedMs));
        Assert.That(current.ActiveMs, Is.EqualTo(activeMs));
    }

    [Test]
    public void 시청_이력은_5초마다_미확정_항목만_보낸다()
    {
        var history = _buffs.Presentation;
        int session = history.BeginAccount();
        history.Restore(session, null);
        Enter(0, 0);
        history.Complete(session, false);
        _nowMs += 4999;
        _playTime.SaveIfDue();
        Assert.That(_saves.Sent, Is.Empty);
        _saves.IsSaved = false;
        _nowMs++;
        _playTime.SaveIfDue();
        var json = JsonSerializer.SerializeToElement(_saves.Sent[0]).GetProperty("presentation_state");
        Assert.IsTrue(json.GetProperty("buff_normal_seen").GetBoolean());
        Assert.IsFalse(json.TryGetProperty("buff_special_seen", out _));
        Assert.IsTrue(history.Changes().Normal);
        _saves.IsSaved = true;
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.IsTrue(_saves.Sent[1].Presentation.Normal);
        Assert.IsNull(history.Changes());
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.IsFalse(JsonSerializer.SerializeToElement(_saves.Sent[2]).TryGetProperty("presentation_state", out _));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 시청_저장_중_추가_완료와_재로그인을_구분한다(bool login)
    {
        var history = _buffs.Presentation;
        int session = history.BeginAccount();
        history.Restore(session, null);
        Enter(0, 0);
        history.Complete(session, false);
        var pending = _saves.Pending = new UniTaskCompletionSource<bool>();
        var saving = _playTime.SaveAsync();
        if (login)
        {
            history.EndAccount();
            session = history.BeginAccount();
        }
        history.Complete(session, true);
        pending.TrySetResult(true);
        Assert.AreEqual(!login, saving.GetAwaiter().GetResult());
        Assert.AreEqual(!login, history.Normal);
        Assert.IsFalse(history.Changes().Normal);
        Assert.IsTrue(history.Changes().Special);
    }

    [Test]
    public void 옛_서버에는_시청_이력_키를_보내지_않고_지원을_확인하면_보류분을_보낸다()
    {
        var history = _buffs.Presentation;
        int session = history.BeginAccount();
        Enter(0, 0);
        history.Complete(session, false);
        Assert.IsTrue(_playTime.SaveAsync().GetAwaiter().GetResult());
        Assert.AreEqual(1, _saves.Sent.Count);
        Assert.IsFalse(Payload(0).TryGetProperty("presentation_state", out _));
        Assert.IsTrue(history.Changes().Normal);

        history.Restore(session, new BuffPresentationDto());
        Assert.IsTrue(_playTime.SaveAsync().GetAwaiter().GetResult());
        Assert.IsTrue(Payload(1).GetProperty("presentation_state").GetProperty("buff_normal_seen").GetBoolean());
        Assert.IsNull(history.Changes());
    }

    [Test]
    public void 이탈_저장_중_완료한_시청_이력은_이어_보낸다()
    {
        var history = _buffs.Presentation;
        int session = history.BeginAccount();
        history.Restore(session, null);
        Enter(0, 0);
        var pending = _saves.Pending = new UniTaskCompletionSource<bool>();
        var saving = _playTime.SaveOnTabExitAsync();
        history.Complete(session, true);
        _saves.Pending = null;
        pending.TrySetResult(true);
        Assert.IsTrue(saving.GetAwaiter().GetResult());
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.IsTrue(_saves.Sent[1].Presentation.Special);
        Assert.IsNull(_saves.Sent[1].PlayTime);
        Assert.IsNull(history.Changes());
    }

    private class FakePlayStateRepository : PlayStateRepository
    {
        public FakePlayStateRepository() : base(null)
        {
        }

        public List<PlayStateDto> Sent { get; } = new();
        public bool IsSaved { get; set; } = true;
        public UniTaskCompletionSource<bool> Pending { get; set; }

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            Sent.Add(state);
            return Pending?.Task ?? UniTask.FromResult(IsSaved);
        }
    }

    private class FakeRunRepository : RunRepository
    {
        public FakeRunRepository() : base(null)
        {
        }

        public string BalanceVersionId { get; set; }
        public long ElapsedMs { get; set; }
        public long ActiveMs { get; set; }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            using var state = System.Text.Json.JsonDocument.Parse($@"{{""storage"":[null,null,null,null,null],
                ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":3}},
                ""buffs"":[],""run"":{{""forge_stage"":3}}}}");
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 5,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto
                    {
                        RunId = "run",
                        Status = "in_progress",
                        BalanceVersionId = BalanceVersionId,
                        ElapsedMs = ElapsedMs,
                        ActiveMs = ActiveMs
                    }
                },
                StateChanges = state.RootElement.Clone()
            });
        }
    }
}
