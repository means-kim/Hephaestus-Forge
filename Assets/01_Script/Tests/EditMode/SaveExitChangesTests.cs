using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class SaveExitChangesTests
{
    private Runs _repository;
    private GameRequestManager _requests;
    private RunManager _runs;
    private TutorialManager _tutorial;
    private Saves _saves;
    private PauseRunManager _pause;
    private CodexManager _book;
    private BuffManager _buffs;
    private PlayTimeManager _time;
    private UniTaskCompletionSource<bool> _bookReply;
    private List<CodexProgressDto> _bookSaves;

    [SetUp]
    public void SetUp()
    {
        var data = EquipmentTestData.CreateMasterData();
        var status = new RequestStatusManager();
        _buffs = new BuffManager(status, new BuffTimer(() => 0));
        var currency = new CurrencyManager(data);
        var equipment = new EquipmentManager(data);
        _bookSaves = new List<CodexProgressDto>();
        _bookReply = new UniTaskCompletionSource<bool>();
        var bookRepository = new CodexRepository(changes =>
        {
            _bookSaves.Add(changes);
            return _bookReply.Task;
        });
        var bookData = new MasterDataManager(null, null, null);
        var item = new BalanceRuleDto
        {
            SystemType = "codex",
            ContentId = "codex_items",
            RuleLevel = 1,
            RuleData = JsonSerializer.Deserialize<JsonElement>(@"{""category"":""relic"",""content_id"":""R20""}")
        };
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(bookData, new BalanceRuleSet("test", new[] { item }));
        _book = new CodexManager(bookData, bookRepository, _buffs, status, null);
        var state = new RunStateManager(currency, equipment, null, null, _buffs, null, _book);
        var version = new RunVersion();
        _requests = new GameRequestManager(null, null, null, version);
        var enhance = new EnhanceManager(null, data, _requests, status, currency, equipment, _buffs, null, state, () => 0);
        _repository = new Runs(data.Rules.VersionId);
        _runs = new RunManager(_repository, version, data, _requests, status, _buffs, enhance, state);
        _tutorial = new TutorialManager(_buffs);
        _runs.Left += _tutorial.Leave;
        _saves = new Saves();
        _time = new PlayTimeManager(_saves, _runs, _buffs, status, new PausableClock(() => 0), _tutorial);
        _pause = new PauseRunManager(_runs, status, _time, () => false);
        _runs.ResumeAsync().GetAwaiter().GetResult();
        _tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void QueuedExitCannotSendNextLoginHistory(bool supportedFirst)
    {
        var history = _buffs.Presentation;
        var supported = JsonSerializer.Deserialize<JsonElement>(@"{""presentation_state"":{}}");
        var legacy = JsonSerializer.Deserialize<JsonElement>("{}");
        history.BeginAccount();
        _buffs.ApplyStateChanges(supportedFirst ? supported : legacy);
        history.Complete(history.Session, false);
        var first = _time.SaveAsync();
        var queued = _time.SaveOnTabExitAsync();
        Assert.AreEqual(supportedFirst, _saves.Sent[0].Presentation != null);
        history.EndAccount();
        history.BeginAccount();
        _buffs.ApplyStateChanges(supportedFirst ? legacy : supported);
        history.Complete(history.Session, true);
        _saves.First.TrySetResult(true);
        Assert.IsFalse(first.GetAwaiter().GetResult());
        Assert.AreEqual(1, _saves.Sent.Count);
        Assert.IsFalse(queued.GetAwaiter().GetResult());
        Assert.IsFalse(history.Normal);
        Assert.IsTrue(history.Changes().Special);
        Assert.AreEqual(!supportedFirst, history.IsServerReady);
    }

    [Test]
    public void LoginWithoutBookCannotInheritPreviousBookmarkOrPendingReads()
    {
        string session = "first";
        _book.RequestContext = () => (session, "run");
        CodexStateDto Snapshot() => new()
        {
            Growth = new CodexGrowthDto { Target = 55 },
            LastCategory = "equipment",
            Entries = new[] { new CodexEntryDto { Category = "relic", ContentId = "R20", IsNew = true } }
        };
        _book.Resume(Snapshot());
        Assert.IsTrue(_book.Open());
        _book.MarkCover();
        _book.Display("relic");
        _book.Close();
        var old = _book.FlushAsync();
        session = null;
        _book.Restore(Snapshot());
        Assert.IsFalse(_book.CoverSeen);
        Assert.IsNull(_book.Growth);
        session = "second";
        Assert.IsFalse(_book.Open());
        Assert.AreEqual("equipment", _book.LastCategory);
        Assert.IsTrue(_book.SaveBeforeLeavingAsync().GetAwaiter().GetResult());
        _book.Restore(Snapshot());
        _bookReply.TrySetResult(true);
        old.GetAwaiter().GetResult();
        Assert.AreEqual(1, _book.Unread);
        Assert.AreEqual("equipment", _book.LastCategory);
        Assert.IsFalse(_book.CoverSeen);
        Assert.AreEqual(1, _bookSaves.Count);
    }

    [Test]
    public void TitleWaitsForBookmarkAndReadConfirmationBeforeLeaving()
    {
        _book.Resume(new CodexStateDto
        {
            Growth = new CodexGrowthDto { Target = 55 },
            LastCategory = "equipment",
            Entries = new[] { new CodexEntryDto { Category = "relic", ContentId = "R20", IsNew = true } }
        });
        Assert.IsTrue(_book.Open());
        _book.Display("relic");
        _book.Close();
        _pause.Pause();
        var leaving = _pause.SaveAndLeaveAsync();
        Assert.AreEqual(1, _bookSaves.Count);
        Assert.AreEqual("relic", _bookSaves[0].LastCategory);
        CollectionAssert.AreEqual(new[] { "R20" }, _bookSaves[0].Seen);
        Assert.IsEmpty(_saves.Sent);
        _bookReply.TrySetResult(false);
        leaving.GetAwaiter().GetResult();
        Assert.AreEqual(PauseState.Failed, _pause.State);
        Assert.IsTrue(_runs.IsPlaying);
        _bookReply = new UniTaskCompletionSource<bool>();
        var retry = _pause.SaveAndLeaveAsync();
        _bookReply.TrySetResult(true);
        Assert.AreEqual(2, _bookSaves.Count);
        Assert.AreEqual("relic", _bookSaves[1].LastCategory);
        CollectionAssert.AreEqual(new[] { "R20" }, _bookSaves[1].Seen);
        Assert.AreEqual(1, _saves.Sent.Count);
        _saves.First.TrySetResult(true);
        retry.GetAwaiter().GetResult();
        Assert.IsFalse(_runs.IsPlaying);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LogoutInvalidatesPendingRecoveryBeforeApplyingSave(bool check)
    {
        _runs.Leave();
        var confirmation = new UniTaskCompletionSource<bool>();
        _runs.ConfirmRecovery = _ => confirmation.Task;
        var previous = check ? _runs.CheckAsync().AsUniTask() : _runs.ResumeAsync();
        new LeaveRunUseCase(_runs).Execute();
        _runs.ConfirmRecovery = null;
        _repository.Id = "second";
        _runs.CheckAsync().GetAwaiter().GetResult();
        _runs.ResumeAsync().GetAwaiter().GetResult();
        var current = _runs.Run;
        confirmation.TrySetResult(true);
        Assert.AreEqual("second", _runs.Saved.RunId);
        Assert.AreSame(current, _runs.Run);
        Assert.Throws<RequestAbandonedException>(() => previous.GetAwaiter().GetResult());
    }

    [Test]
    public void LateRetryCannotReenterAfterLogout()
    {
        _runs.Leave();
        var previous = _runs.StartAsync();
        new LeaveRunUseCase(_runs).Execute();
        _repository.Start.TrySetResult(_repository.Entry("old-retry"));
        Assert.IsFalse(_runs.IsPlaying);
        Assert.Throws<RequestAbandonedException>(() => previous.GetAwaiter().GetResult());
    }

    [TestCase("run", true)]
    [TestCase("other", false)]
    public void WaitForSyncBeforeContinuing(string resultRun, bool stillPlaying)
    {
        _pause.SetAway(true);
        var loading = _requests.ReloadState();
        _pause.SetAway(false);
        _pause.Continue();
        Assert.AreEqual(PauseState.Waiting, _pause.State);
        _repository.Sync.TrySetResult(_repository.Entry(resultRun));
        loading.GetAwaiter().GetResult();
        _pause.Refresh();
        Assert.AreEqual(stillPlaying, _runs.IsPlaying);
        Assert.AreEqual(stillPlaying ? PauseState.Paused : PauseState.Playing, _pause.State);
        Assert.AreEqual("run", _runs.Run.RunId);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void PreviousSyncCannotReplaceOrCloseNewRun(bool success)
    {
        var loading = _requests.ReloadState();
        _runs.Leave();
        _runs.ResumeAsync().GetAwaiter().GetResult();
        var current = _runs.Run;
        _repository.Sync.TrySetResult(success ? _repository.Entry("run") : new RpcResponseDto<RunEntryDto>());
        loading.GetAwaiter().GetResult();
        Assert.IsTrue(_runs.IsPlaying);
        Assert.AreSame(current, _runs.Run);
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void ExitWaitsForChangesMadeDuringSave(bool title, bool success)
    {
        if (title)
        {
            _pause.Pause();
            _pause.SaveAndLeaveAsync().Forget();
        }
        else
        {
            _pause.SetAway(true);
            _pause.SetAway(false);
        }

        _tutorial.Observe(TutorialTrigger.Ether, 0);
        Assert.AreEqual(1, _saves.Sent.Count);
        _saves.First.TrySetResult(true);
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.IsTrue(_runs.IsPlaying);
        Assert.AreEqual(title, _saves.Sent[0].Suspend);
        Assert.IsFalse(_saves.Sent[1].Suspend);
        Assert.IsNull(_saves.Sent[1].PlayTime);
        CollectionAssert.AreEqual(new[] { "T07" }, _saves.Sent[1].Tutorial.Pending);
        _saves.Second.TrySetResult(success);
        Assert.AreEqual(2, _saves.Sent.Count);
        Assert.AreEqual(!title || !success, _runs.IsPlaying);
        Assert.AreEqual(success, _tutorial.Changes(out _) == null);
        if (!success)
        {
            Assert.AreEqual(PauseState.Failed, _pause.State);
        }
    }

    private sealed class Saves : PlayStateRepository
    {
        public Saves() : base(null) { }
        public List<PlayStateDto> Sent { get; } = new();
        public UniTaskCompletionSource<bool> First { get; } = new();
        public UniTaskCompletionSource<bool> Second { get; } = new();

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            Sent.Add(state);
            return Sent.Count == 1 ? First.Task : Second.Task;
        }
    }

    private sealed class Runs : RunRepository
    {
        private readonly string _rules;
        public string Id { get; set; } = "run";
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> Start { get; } = new();
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> Sync { get; } = new();
        public Runs(string rules) : base(null) => _rules = rules;

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            return mode == "sync" ? Sync.Task : UniTask.FromResult(Entry(Id));
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
            => Start.Task;

        public RpcResponseDto<RunEntryDto> Entry(string id)
        {
            var run = new RunSummaryDto { RunId = id, BalanceVersionId = _rules, Status = "in_progress" };
            return new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto { Run = run },
                StateChanges = JsonSerializer.Deserialize<JsonElement>("{}")
            };
        }
    }
}
