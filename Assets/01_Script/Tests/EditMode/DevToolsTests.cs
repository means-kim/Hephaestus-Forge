#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class DevToolsTests
{
    private RequestStatusManager _status;
    private AuthManager _auth;
    private RunManager _run;
    private BuffManager _buffs;
    private DevToolsUseCase _tools;
    private FakeRepository _repository;

    [SetUp]
    public void SetUp()
    {
        _status = new RequestStatusManager();
        _auth = new AuthManager(null, null, null);
        _repository = new FakeRepository();
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        var version = new RunVersion();
        var requests = new GameRequestManager(null, _auth, null, version);
        _run = new RunManager(null, version, null, requests, _status, _buffs, null, null);
        _tools = new DevToolsUseCase(new DevToolsManager(_repository, _auth, _run, null, _status, _buffs));
        SignIn(true);
    }

    private void SignIn(bool developer)
    {
        var player = new PlayerStateDto
        {
            SessionId = Guid.NewGuid().ToString(),
            Profile = new ProfileDto { IsDeveloper = developer }
        };
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player)).SetValue(_auth, player);
    }

    private void Enter()
    {
        typeof(RunManager).GetProperty(nameof(RunManager.Run)).SetValue(_run, new RunSummaryDto { RunId = "test" });
        foreach (string name in new[] { "_inputLock", "_timerPause" })
        {
            var field = typeof(RunManager).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            ((IDisposable)field.GetValue(_run)).Dispose();
            field.SetValue(_run, null);
        }
    }

    [Test]
    public void OrdinaryProfileCannotOpenOrSend()
    {
        SignIn(false);
        _tools.RequestResetAsync().GetAwaiter().GetResult();
        Enter();
        _tools.Open();
        _tools.ExecuteAsync(0, "").GetAwaiter().GetResult();
        Assert.IsFalse(_tools.Opened);
        Assert.AreEqual(0, _repository.Calls);
    }

    [Test]
    public void SessionChangeDropsLateInspectionAndReleasesOnlyOwnedLocks()
    {
        Enter();
        _tools.Open();
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);
        var first = _tools.ExecuteAsync(0, "");
        _tools.ExecuteAsync(0, "").GetAwaiter().GetResult();
        Assert.AreEqual(1, _repository.Calls);
        using (_buffs.PauseTimer())
        {
            SignIn(true);
            _tools.RefreshSession();
            _repository.Complete(true);
            first.GetAwaiter().GetResult();
            Assert.IsFalse(_tools.Opened);
            Assert.IsFalse(_status.IsInputLocked);
            Assert.IsTrue(_buffs.IsTimerPaused);
            Assert.AreEqual("", _tools.Output);
        }
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public void TitleResetOnlyRequestsWarningAfterAuthorization(bool allowed, int expected)
    {
        int warnings = 0;
        _tools.ResetWarningRequested += () => warnings++;
        var task = _tools.RequestResetAsync();
        Assert.AreEqual(0, warnings);
        _repository.Complete(allowed);
        task.GetAwaiter().GetResult();
        Assert.AreEqual(expected, warnings);
        Assert.IsTrue(_status.IsInputLocked);
    }

    [Test]
    public void CommandsNeverSendAccountOrRole()
    {
        var commands = DevCommand.All.Append(DevCommand.Reset).ToArray();
        Assert.AreEqual(16, commands.Select(c => c.Action).Distinct().Count());
        foreach (var command in commands)
        {
            var payload = command.Payload(" 123 ");
            Assert.AreEqual(2, payload.Count);
            Assert.AreEqual(command.Action, payload["action"]);
            Assert.AreEqual(command.Hint == null ? "" : "123", payload["value"]);
        }
    }

    private sealed class FakeRepository : DevToolsRepository
    {
        private readonly UniTaskCompletionSource<RpcResponseDto<JsonElement>> _pending = new();

        public FakeRepository() : base(null, null)
        {
        }

        public int Calls { get; private set; }

        public override UniTask<RpcResponseDto<JsonElement>> ExecuteAsync(DevCommand command, string value)
        {
            Calls++;
            return _pending.Task;
        }

        public void Complete(bool allowed)
        {
            _pending.TrySetResult(new RpcResponseDto<JsonElement>
            {
                Success = allowed,
                Result = JsonSerializer.Deserialize<JsonElement>(@"{""data"":{""open_reset_confirmation"":true}}")
            });
        }
    }
}
#endif
