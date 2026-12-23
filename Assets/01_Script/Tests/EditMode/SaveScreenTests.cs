using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class SaveScreenTests
{
    private SaveScreenManager _manager;
    private SaveScreenUseCase _actions;
    private RequestStatusManager _requests;
    private RunVersion _version;
    private UniTaskCompletionSource<RpcResponseDto<SaveResetDto>> _reply;
    private double _now;
    private string _session;
    private bool _title;
    private int _calls;
    private int _logins;
    private string _rpc;
    private string _run;
    private long? _expected;
    private string _payload;

    [SetUp]
    public void Setup()
    {
        _session = "session";
        _title = true;
        _now = 0;
        _calls = 0;
        _logins = 0;
        _reply = new UniTaskCompletionSource<RpcResponseDto<SaveResetDto>>();
        _requests = new RequestStatusManager();
        _version = new RunVersion();
        _manager = new SaveScreenManager(new SaveResetRepository(Send), _requests, _version,
            () => _session, () => _title, () => _now);
        _manager.RequireLogin += () => _logins++;
        _actions = new SaveScreenUseCase(_manager);
    }

    private UniTask<RpcResponseDto<SaveResetDto>> Send(string rpc, string run, long? version, object payload)
    {
        _calls++;
        _rpc = rpc;
        _run = run;
        _expected = version;
        _payload = JsonSerializer.Serialize(payload);
        return _reply.Task;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RecoveryWaitsForConfirmationAndSuppressesReplay(bool recovered)
    {
        string json = recovered
            ? @"{""success"":true,""request_id"":""A"",""message"":""복구됨"",""result"":{""save_recovered"":true}}"
            : @"{""success"":false,""request_id"":""B"",""message"":""백업 없음"",""error_code"":""SAVE_FAILED"",""state_changes"":{""save_recovery"":""unavailable""},""result"":null}";
        UniTask<SaveRecoveryDecision> Handle()
        {
            var response = RpcResponseReader.Read<JsonElement>(json);
            bool flag = response.Success && response.Result.GetProperty("save_recovered").GetBoolean();
            return _manager.HandleAsync(response, flag);
        }
        var waiting = Handle();
        Assert.AreEqual(UniTaskStatus.Pending, waiting.Status);
        _actions.Warn();
        _actions.BeginHold();
        Assert.AreEqual(recovered ? SaveScreenState.Recovered : SaveScreenState.NoBackup, _actions.State);
        Assert.AreEqual(recovered ? "복구됨" : "백업 없음", _actions.Message);
        Assert.AreEqual(SaveRecoveryDecision.Stop, Handle().GetAwaiter().GetResult());
        _actions.Confirm();
        Assert.AreEqual(recovered ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop, waiting.GetAwaiter().GetResult());
        Assert.AreEqual(SaveRecoveryDecision.Stop, Handle().GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        Assert.AreEqual(0, _calls);
    }

    [Test]
    public void DisconnectStopsPendingRecoveryAndNewSessionHasIndependentNotices()
    {
        var response = new RpcResponseDto<RunEntryDto> { Success = true, RequestId = "recovery" };
        Assert.AreEqual(SaveRecoveryDecision.Normal, _manager.HandleAsync(response, false).GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        var old = _manager.HandleAsync(response, true);
        _actions.Disconnect();
        Assert.AreEqual(SaveRecoveryDecision.Stop, old.GetAwaiter().GetResult());
        _session = "next";
        var current = _manager.HandleAsync(response, true);
        Assert.AreEqual(SaveScreenState.Recovered, _actions.State);
        _actions.Confirm();
        Assert.AreEqual(SaveRecoveryDecision.Normal, current.GetAwaiter().GetResult());
        Assert.AreEqual(0, _calls);
    }

    [Test]
    public void ResetCannotStartOutsideSignedInIdleTitle()
    {
        _session = null;
        _actions.Warn();
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        _session = "session";
        _title = false;
        _actions.Warn();
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        _title = true;
        var choice = _requests.AskRetryAsync();
        _actions.Warn();
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        _requests.ChooseRetry(false);
        choice.GetAwaiter().GetResult();
        _requests.End();
        Assert.AreEqual(0, _calls);
    }

    [Test]
    public void ReloadOnlyOnceAndLeaveUnrelatedFailuresToCaller()
    {
        var response = RpcResponseReader.Read<JsonElement>(
            @"{""success"":false,""request_id"":""C"",""error_code"":""SAVE_FAILED"",""state_changes"":{""save_recovery"":""reload_required""}}");
        Assert.AreEqual(SaveRecoveryDecision.Reload, _manager.HandleAsync(response, false).GetAwaiter().GetResult());
        Assert.AreEqual(SaveRecoveryDecision.Stop, _manager.HandleAsync(response, false).GetAwaiter().GetResult());
        response.ErrorCode = "VERSION_CONFLICT";
        Assert.AreEqual(SaveRecoveryDecision.Normal, _manager.HandleAsync(response, false).GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        Assert.AreEqual(0, _calls);
    }

    [TestCase("release")]
    [TestCase("cancel")]
    [TestCase("request")]
    [TestCase("session")]
    [TestCase("version")]
    [TestCase("leave")]
    public void InterruptedHoldNeverSends(string reason)
    {
        _actions.BeginHold();
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
        _actions.Warn();
        _actions.BeginHold();
        _now = 2.999;
        _actions.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, _calls);
        switch (reason)
        {
            case "release": _actions.Release(); break;
            case "cancel": _actions.Cancel(); break;
            case "request":
                var choice = _requests.AskRetryAsync();
                _requests.ChooseRetry(false);
                choice.GetAwaiter().GetResult();
                _requests.End();
                break;
            case "session": _session = "another"; break;
            case "version": _version.Start("new", 4); break;
            case "leave": _title = false; break;
        }
        _now = 5;
        _actions.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, _calls);
        Assert.AreEqual(0, _actions.Progress);
        if (reason == "release")
        {
            _actions.BeginHold();
            _now = 6.5;
            _actions.TickAsync().GetAwaiter().GetResult();
            Assert.AreEqual(0.5f, _actions.Progress);
            Assert.AreEqual(0, _calls);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void HoldSendsConfirmedRequestOnceAndWaitsForAcknowledgement(bool hasRun)
    {
        // RunManager는 타이틀에 있는 동안 게임 입력을 계속 잠근다.
        using var titleLock = _requests.LockInput();
        if (hasRun)
        {
            _version.Start("run", 7);
        }
        var pending = SendAfterHold();
        _actions.BeginHold();
        _actions.Cancel();
        _actions.Confirm();
        _actions.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(SaveScreenState.Sending, _actions.State);
        Assert.AreEqual(1, _calls);
        Assert.AreEqual("reset_game_data", _rpc);
        Assert.AreEqual(hasRun ? "run" : null, _run);
        Assert.AreEqual(hasRun ? 7L : (long?)null, _expected);
        Assert.AreEqual(@"{""confirm"":true}", _payload);
        _reply.TrySetResult(RpcResponseReader.Read<SaveResetDto>(@"{""success"":true,""result"":{""reset"":true}}"));
        pending.GetAwaiter().GetResult();
        Assert.AreEqual(SaveScreenState.Completed, _actions.State);
        Assert.AreEqual(0, _logins);
        _actions.Confirm();
        _actions.Confirm();
        _actions.Warn();
        Assert.AreEqual(1, _logins);
        Assert.IsTrue(_requests.IsInputLocked);
        Assert.AreEqual(SaveScreenState.Closed, _actions.State);
    }

    [TestCase("reject", SaveScreenState.Rejected)]
    [TestCase("missing", SaveScreenState.Unknown)]
    [TestCase("lost", SaveScreenState.Unknown)]
    [TestCase("changed", SaveScreenState.Closed)]
    [TestCase("disconnect", SaveScreenState.Warning)]
    public void FailedOrStaleRequestCannotShowCompletion(string reason, SaveScreenState expected)
    {
        var pending = SendAfterHold();
        if (reason == "disconnect")
        {
            _manager.Disconnect();
            _session = "new";
            _actions.Warn();
        }
        if (reason == "changed")
        {
            _session = "other";
        }
        if (reason == "lost")
        {
            _reply.TrySetCanceled();
        }
        else
        {
            _reply.TrySetResult(new RpcResponseDto<SaveResetDto>
            {
                Success = reason != "reject",
                Result = reason == "missing" ? null : new SaveResetDto { Reset = true }
            });
        }
        pending.GetAwaiter().GetResult();
        Assert.AreEqual(expected, _actions.State);
        Assert.AreEqual(0, _logins);
        Assert.AreEqual(1, _calls);
    }

    private UniTask SendAfterHold()
    {
        _actions.Warn();
        _actions.BeginHold();
        _now = 3;
        return _actions.TickAsync();
    }
}
