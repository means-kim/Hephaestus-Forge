using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 일시정지 화면의 타이틀 이동 저장과 탭 복귀가 겹치는 순서를 확인한다.
public class PauseRunTests
{
    private double _nowMs;
    private RequestStatusManager _status;
    private BuffManager _buffs;
    private RunManager _run;
    private FakeSaves _saves;
    private PauseRunManager _pause;
    private PauseRunUseCase _actions;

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
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        var enhance = new EnhanceManager(
            null, masterData, requests, _status, currency, equipment, _buffs, sell, runState, () => _nowMs);
        _run = new RunManager(
            new FakeRuns(masterData.Rules.VersionId), version, masterData, requests, _status, _buffs, enhance, runState);
        _saves = new FakeSaves();
        var time = new PlayTimeManager(_saves, _run, _buffs, _status, new PausableClock(() => _nowMs));
        _pause = new PauseRunManager(_run, _status, time, () => false);
        _actions = new PauseRunUseCase(_pause, () => false, () => false, () => false);
        Enter();
    }

    [Test]
    public void RepeatedTitleFailureNeverResumesOrLeavesWithoutConsent()
    {
        _saves.IsSaved = false;
        _actions.Pause();
        for (int sent = 1; sent <= 2; sent++)
        {
            _actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
            Assert.AreEqual(PauseState.Failed, _actions.State);
            Assert.AreEqual(sent, _saves.Sent.Count);
        }

        // 저장하지 못한 채 계속하기나 ESC로 넘어가지 않는다.
        _actions.Continue();
        _actions.Escape();
        Assert.AreEqual(PauseState.Failed, _actions.State);

        // 손실 경고에서는 저장을 보내지 않고, ESC는 경고만 닫는다.
        _actions.WarnLoss();
        _actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
        Assert.AreEqual(2, _saves.Sent.Count);
        _actions.Escape();
        Assert.AreEqual(PauseState.Failed, _actions.State);
        _actions.AcceptLoss();
        Assert.IsTrue(_run.IsPlaying);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);

        _actions.WarnLoss();
        _actions.AcceptLoss();
        Assert.IsFalse(_run.IsPlaying);
        AssertUnlockedAfterReentry();
    }

    // 통신 실패 창이 뜬 동안 ESC는 뒤의 확인창·상세·도움말·메뉴를 닫지 않는다. 끝난 뒤에는 한 번에 하나만 닫는다.
    [Test]
    public void EscapeKeepsWindowsBehindRetryPrompt()
    {
        var open = new List<string> { "confirmation", "detail", "menu" };
        var actions = new PauseRunUseCase(
            _pause, () => open.Remove("confirmation"), () => open.Remove("detail"), () => open.Remove("menu"));
        UniTask<bool> choice = _status.AskRetryAsync();
        actions.Escape();
        Assert.AreEqual(RequestStatus.Failed, _status.Status);
        Assert.AreEqual(3, open.Count);
        Assert.AreEqual(PauseState.Playing, actions.State);

        _status.ChooseRetry(false);
        Assert.IsFalse(choice.GetAwaiter().GetResult());
        _status.End();
        for (int left = 2; left >= 0; left--)
        {
            actions.Escape();
            Assert.AreEqual(left, open.Count);
            Assert.AreEqual(PauseState.Playing, actions.State);
        }
        actions.Escape();
        Assert.AreEqual(PauseState.Paused, actions.State);
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void TabReturnDuringTitleSaveKeepsItsResult(bool success, bool replyWhileAway)
    {
        _actions.Pause();
        var reply = _saves.Pending = new UniTaskCompletionSource<bool>();
        UniTask leaving = _actions.SaveAndLeaveAsync();
        _pause.SetAway(true);
        // 보내던 저장과 같은 내용을 이탈 때 다시 보내지 않는다.
        Assert.AreEqual(1, _saves.Sent.Count);
        _saves.Pending = null;
        if (replyWhileAway)
        {
            reply.TrySetResult(success);
            _pause.SetAway(false);
        }
        else
        {
            _pause.SetAway(false);
            Assert.AreEqual(PauseState.Saving, _actions.State);
            _actions.Continue();
            Assert.AreEqual(PauseState.Saving, _actions.State);
            reply.TrySetResult(success);
        }
        leaving.GetAwaiter().GetResult();
        Assert.AreEqual(!success, _run.IsPlaying);
        if (!success)
        {
            Assert.IsTrue(_actions.Available);
            Assert.AreEqual(PauseState.Failed, _actions.State);
            _actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
            Assert.IsTrue(_saves.Sent[1].Suspend);
            Assert.IsFalse(_run.IsPlaying);
        }
        AssertUnlockedAfterReentry();
    }

    [TestCase(PauseState.Failed)]
    [TestCase(PauseState.ConfirmLoss)]
    public void TabReturnKeepsFailureChoice(PauseState state)
    {
        _saves.IsSaved = false;
        _actions.Pause();
        _actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
        if (state == PauseState.ConfirmLoss)
        {
            _actions.WarnLoss();
        }
        _pause.SetAway(true);
        // 화면을 벗어난 동안에는 손실 확인을 받지 않는다.
        _actions.AcceptLoss();
        _actions.WarnLoss();
        Assert.IsTrue(_run.IsPlaying);
        _pause.SetAway(false);
        Assert.AreEqual(state, _actions.State);
        // 이탈 저장은 보내지만 타이틀 이동으로 표시하지 않는다.
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.IsFalse(_saves.Sent[1].Suspend);
        if (state == PauseState.Failed)
        {
            _actions.WarnLoss();
        }
        _actions.AcceptLoss();
        Assert.IsFalse(_run.IsPlaying);
        AssertUnlockedAfterReentry();
    }

    [Test]
    public void TabReturnWaitsForSentRequestBeforeContinue()
    {
        _status.Begin();
        _pause.SetAway(true);
        _pause.SetAway(false);
        _actions.Continue();
        _actions.Escape();
        Assert.AreEqual(PauseState.Waiting, _actions.State);
        // 결과를 받기 전에는 타이틀로도 나가지 않는다. 이탈 저장 한 번만 보낸다.
        _actions.SaveAndLeaveAsync().GetAwaiter().GetResult();
        Assert.IsTrue(_run.IsPlaying);
        Assert.AreEqual(1, _saves.Sent.Count);
        _status.End();
        _pause.Refresh();
        Assert.AreEqual(PauseState.Paused, _actions.State);
        Assert.IsTrue(_status.IsInputLocked);
        _actions.Continue();
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    // 연출 중 이탈한 사이 회차가 끝나면, 복귀한 엔딩과 결과 화면을 대기 창이 가리지 않는다.
    [TestCase(true)]
    [TestCase(false)]
    public void ReturnAfterRunEndsDoesNotShowPause(bool leftBeforeReturn)
    {
        IDisposable effect = _status.LockInput();
        _pause.SetAway(true);
        Assert.AreEqual(PauseState.Waiting, _actions.State);
        if (!leftBeforeReturn)
        {
            _pause.SetAway(false);
            Assert.AreEqual(PauseState.Waiting, _actions.State);
        }
        _run.Leave();
        effect.Dispose();
        _pause.SetAway(false);
        _pause.Refresh();
        Assert.AreEqual(PauseState.Playing, _actions.State);

        // 결과 화면에서 다시 나갔다 와도 열리지 않는다.
        _pause.SetAway(true);
        _pause.SetAway(false);
        _pause.Refresh();
        Assert.AreEqual(PauseState.Playing, _actions.State);
        AssertUnlockedAfterReentry();
    }

    // 창을 다시 고르는 클릭으로 계속하거나 타이틀로 나가지 않는다. 다음 클릭은 그대로 받는다.
    [Test]
    public void ReturnClickKeepsPauseUntilNextClick()
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        var root = UnityEngine.Object.Instantiate(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/PauseRun.prefab"));
        try
        {
            var view = root.GetComponentInChildren<PauseRunView>(true);
            object Field(string name) => typeof(PauseRunView).GetField(name, Private).GetValue(view);
            view.Initialize(_actions);
            _pause.SetAway(true);
            _pause.SetAway(false);
            int sent = _saves.Sent.Count;
            typeof(PauseRunView).GetMethod("OnApplicationFocus", Private).Invoke(view, new object[] { true });
            ((Button)Field("_title")).onClick.Invoke();
            ((Button)Field("_resume")).onClick.Invoke();
            Assert.AreEqual(PauseState.Paused, _actions.State);
            Assert.AreEqual(sent, _saves.Sent.Count);

            var guard = (FocusReturnGuard)Field("_returned");
            guard.Tick(false);
            guard.Tick(false);
            ((Button)Field("_resume")).onClick.Invoke();
            Assert.AreEqual(PauseState.Playing, _actions.State);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private void Enter() => _run.ResumeAsync().GetAwaiter().GetResult();

    private void AssertUnlockedAfterReentry()
    {
        Enter();
        Assert.AreEqual(PauseState.Playing, _actions.State);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    private class FakeSaves : PlayStateRepository
    {
        public FakeSaves() : base(null)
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

    private class FakeRuns : RunRepository
    {
        private readonly string _versionId;

        public FakeRuns(string versionId) : base(null)
        {
            _versionId = versionId;
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            using var state = JsonDocument.Parse($@"{{""storage"":[null,null,null,null,null],
                ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":3}},
                ""buffs"":[],""run"":{{""forge_stage"":3}}}}");
            var run = new RunSummaryDto { RunId = "run", Status = "in_progress", BalanceVersionId = _versionId };
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 5,
                Result = new RunEntryDto { Run = run },
                StateChanges = state.RootElement.Clone()
            });
        }
    }
}
