using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class RunManagerTests
{
    private RequestStatusManager _status;
    private BuffManager _buffManager;
    private EquipmentManager _equipmentManager;
    private RunStateManager _runStateManager;
    private RunVersion _runVersion;
    private GameRequestManager _gameRequestManager;
    private FakeRepository _repository;
    private RunManager _runManager;
    private List<(int Stage, bool IsRaised)> _stages;

    [SetUp]
    public void SetUp()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        _status = new RequestStatusManager();
        _buffManager = new BuffManager(_status, new BuffTimer(() => 0));
        _equipmentManager = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        var shop = new ShopManager(null, masterData, _status, currency, relics, synergy, _buffManager);
        _runStateManager = new RunStateManager(currency, _equipmentManager, relics, synergy, _buffManager, shop);
        var sell = new SellManager(
            null, masterData, _status, currency, _equipmentManager, relics, _buffManager, shop, _runStateManager);
        _runVersion = new RunVersion();
        _gameRequestManager = new GameRequestManager(null, null, null, _runVersion);
        var enhance = new EnhanceManager(
            null, masterData, _gameRequestManager, _status, currency, _equipmentManager, _buffManager, sell,
            _runStateManager, () => 0);
        _repository = new FakeRepository { BalanceVersionId = masterData.Rules.VersionId };
        _runManager = new RunManager(
            _repository, _runVersion, masterData, _gameRequestManager, _status, _buffManager, enhance, _runStateManager);
        _stages = new List<(int, bool)>();
        _runStateManager.ForgeStageChanged += (stage, isRaised) => _stages.Add((stage, isRaised));
    }

    [Test]
    public void 회차에_들어가기_전에는_입력과_B02를_막고_들어가면_푼다()
    {
        int entered = 0;
        _runManager.Entered += () => entered++;
        Assert.That(_status.IsInputLocked, Is.True);
        Assert.That(_buffManager.IsTimerPaused, Is.True);

        Run(_runManager.StartAsync());

        Assert.That(_status.IsInputLocked, Is.False);
        Assert.That(_buffManager.IsTimerPaused, Is.False);
        Assert.That(_equipmentManager.Active.CurrentLevel, Is.EqualTo(3));
        Assert.That(_runVersion.RunId, Is.EqualTo("run"));
        Assert.That(_runVersion.SaveVersion, Is.EqualTo(5));
        Assert.That(entered, Is.EqualTo(1));
    }

    [Test]
    public void 새_게임은_타이틀에서_확인한_진행_중인_회차만_교체한다()
    {
        _repository.Status = "game_over";
        Run(_runManager.CheckAsync());
        Run(_runManager.StartAsync());
        Assert.That(_repository.ReplacedRunId, Is.Null);

        _runManager.Leave();
        _repository.Status = "in_progress";
        Run(_runManager.CheckAsync());
        Run(_runManager.StartAsync());
        Assert.That(_repository.ReplacedRunId, Is.EqualTo("run"));
    }

    [Test]
    public void 실행_ID는_회차를_다시_들어가도_같다()
    {
        Run(_runManager.ResumeAsync());
        string first = _repository.ExecutionId;
        _runManager.Leave();
        Run(_runManager.ResumeAsync());
        Assert.That(_repository.ExecutionId, Is.EqualTo(first));
        Assert.That(_repository.Modes, Is.EqualTo(new[] { "resume", "resume" }));
    }

    [Test]
    public void 회차에서_나오면_한_번만_알리고_다시_막는다()
    {
        int left = 0;
        _runManager.Left += () => left++;
        _runManager.Leave();
        Run(_runManager.ResumeAsync());
        _runManager.Leave();
        _runManager.Leave();

        Assert.That(left, Is.EqualTo(1));
        Assert.That(_status.IsInputLocked, Is.True);
        Assert.That(_runVersion.RunId, Is.Null);
    }

    [Test]
    public void 거절되면_들어가지_않는다()
    {
        _repository.ErrorCode = RpcErrorCode.InvalidGameState;
        Assert.Throws<RunRejectedException>(() => Run(_runManager.ResumeAsync()));
        Assert.That(_runManager.IsPlaying, Is.False);
    }

    [Test]
    public void 다시_맞출_때_회차가_끝났으면_나간다()
    {
        Run(_runManager.ResumeAsync());
        _repository.SaveVersion = 9;
        Run(_gameRequestManager.ReloadState());
        Assert.That(_runManager.IsPlaying, Is.True);
        Assert.That(_runVersion.SaveVersion, Is.EqualTo(9));

        _repository.ErrorCode = RpcErrorCode.InvalidGameState;
        Run(_gameRequestManager.ReloadState());
        Assert.That(_runManager.IsPlaying, Is.False);
    }

    [Test]
    public void 초기화할_저장은_끝난_회차도_기억하고_저장이_없으면_비운다()
    {
        _repository.Status = "game_over";
        Run(_runManager.CheckAsync());
        Assert.That(_runVersion.RunId, Is.Null);
        Assert.That(_runManager.Saved.RunId, Is.EqualTo("run"));
        Assert.That(_runManager.Saved.SaveVersion, Is.EqualTo(5));

        _repository.HasSave = false;
        Run(_runManager.CheckAsync());
        Assert.That(_runManager.Saved.RunId, Is.Null);
        Assert.That(_runManager.Saved.SaveVersion, Is.Null);
    }

    [TestCase("check")]
    [TestCase("resume")]
    [TestCase("sync")]
    public void 복구_안내를_확인할_때까지_상태를_반영하지_않는다(string mode)
    {
        if (mode == "sync")
        {
            Run(_runManager.ResumeAsync());
        }

        var notice = new UniTaskCompletionSource<bool>();
        _runManager.ConfirmRecovery = _ => notice.Task;
        _repository.SaveVersion = 9;
        UniTask loading = mode switch
        {
            "check" => _runManager.CheckAsync().AsUniTask(),
            "resume" => _runManager.ResumeAsync(),
            _ => _gameRequestManager.ReloadState()
        };
        Assert.That(_status.IsInputLocked, Is.True);
        Assert.That(_runVersion.SaveVersion, Is.Not.EqualTo(9));

        notice.TrySetResult(true);
        Run(loading);
        Assert.That(_runVersion.SaveVersion, Is.EqualTo(9));
        Assert.That(_status.IsInputLocked, Is.EqualTo(mode == "check"));
    }

    [Test]
    public void 복구할_수_없으면_안내_뒤_들어가지_않고_저장을_기억하지_않는다()
    {
        Run(_runManager.CheckAsync());
        _repository.ErrorCode = RpcErrorCode.SaveFailed;
        _runManager.ConfirmRecovery = _ => UniTask.FromResult(false);
        Assert.Throws<RunRejectedException>(() => Run(_runManager.CheckAsync()));
        Assert.That(_runManager.Saved.RunId, Is.Null);
        Assert.That(_runManager.IsPlaying, Is.False);
    }

    [Test]
    public void 다시_맞추다_안내가_중단되면_회차에서_나간다()
    {
        Run(_runManager.ResumeAsync());
        _runManager.ConfirmRecovery = _ => UniTask.FromResult(false);
        Run(_gameRequestManager.ReloadState());
        Assert.That(_runManager.IsPlaying, Is.False);
    }

    [Test]
    public void 손상된_저장의_거절은_저장을_다시_불러온다()
    {
        Assert.That(RpcErrorCode.NeedsReload(RpcErrorCode.SaveFailed), Is.True);
    }

    [Test]
    public void 대장간은_이어할_때_연출하지_않고_오를_때만_연출한다()
    {
        Run(_runManager.ResumeAsync());
        _runStateManager.Apply(Parse(@"{""run"":{""forge_stage"":4}}"));
        _runStateManager.Apply(Parse(@"{""run"":{""forge_stage"":4}}"));
        _runStateManager.Apply(Parse("{}"));
        Assert.That(_stages, Is.EqualTo(new[] { (3, false), (4, true) }));
    }

    [Test]
    public void 대장간_음악은_여덟_단계를_누적하고_하락해도_회차_최고_단계를_유지한다()
    {
        var stages = new GetForgeStageUseCase(_runStateManager);
        var mix = new ForgeMusicMix();
        int starts = 0;
        stages.Changed += (stage, animate) =>
        {
            if (mix.Show(stage, animate))
            {
                starts++;
            }
        };

        int[] levels = { 0, 5, 15, 30, 50, 75, 99, 100 };
        _runStateManager.Restore(Progress(1, 0));
        for (int stage = 2; stage <= levels.Length; stage++)
        {
            int highest = levels[stage - 1];
            _runStateManager.Apply(Progress(stage, highest));
            mix.Advance(0.36f);
            Assert.That(mix.Level(stage - 1), Is.EqualTo(0.5f));
            for (int slot = 0; slot < stage - 1; slot++)
            {
                Assert.That(mix.Level(slot), Is.EqualTo(1));
            }

            // 하락 응답에 낮은 배경 단계가 와도 진행 중인 페이드가 되돌아가지 않는다.
            if (highest < 100)
            {
                _runStateManager.Apply(Progress(1, highest));
            }
            mix.Advance(0.36f);
            for (int slot = 0; slot < levels.Length; slot++)
            {
                Assert.That(mix.Level(slot), Is.EqualTo(slot < stage ? 1 : 0));
            }
        }
        Assert.That(starts, Is.EqualTo(1));

        // 새 회차에서는 이전 회차의 최고 단계를 물려받지 않는다.
        _runStateManager.Restore(Progress(1, 0));
        Assert.That(mix.Level(0), Is.EqualTo(1));
        Assert.That(mix.Level(1), Is.Zero);

        static JsonElement Progress(int stage, int highest) =>
            Parse($@"{{""run"":{{""forge_stage"":{stage},""highest_level"":{highest}}}}}");
    }

    private static RunResultDto Finished(string id)
    {
        return new RunResultDto
        {
            RunId = id,
            Status = "game_over",
            EndingPhase = "result",
            Statistics = new RunStatisticsDto(),
            InitialGrowth = new CodexGrowthDto(),
            FinalState = new RunFinalStateDto { CodexGrowth = new CodexGrowthDto() }
        };
    }

    [TestCase("old", true)]
    [TestCase("other", false)]
    public void OnlyMatchingCheckKeepsPendingTitleConfirmation(string restoredId, bool expected)
    {
        var results = new RunResultManager();
        var server = new Confirmation();
        var confirmed = new RunEntryDto { Run = new RunSummaryDto { RunId = "old", Status = "game_over" } };
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, server,
            entry => entry == confirmed ? null : Finished(entry.Run.RunId));
        RunEntryDto Check(string id) => new RunEntryDto { Run = new RunSummaryDto { RunId = id, Status = "game_over" } };
        int titles = 0;
        manager.ReturnedToTitle += () => titles++;
        manager.RestoreCheck(Check("old"));
        var pending = manager.ChooseAsync("old", false);
        manager.RestoreCheck(Check(restoredId));
        server.Pending.TrySetResult(new RpcResponseDto<RunEntryDto> { Success = true, Result = confirmed });
        Assert.AreEqual(expected, pending.GetAwaiter().GetResult());
        Assert.AreEqual(expected ? null : restoredId, results.Current?.Report.RunId);
        Assert.AreEqual(expected ? 1 : 0, titles);
    }

    [Test]
    public void RepeatedEndingCheckKeepsSnapshotUntilPhaseAdvances()
    {
        var results = new RunResultManager();
        string phase = "ending";
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, new Confirmation(), entry =>
        {
            var report = Finished(entry.Run.RunId);
            report.Status = "cleared";
            report.EndingPhase = phase;
            return report;
        });
        var entry = new RunEntryDto { Run = new RunSummaryDto { RunId = "old", Status = "cleared" } };
        manager.RestoreCheck(entry);
        var before = results.Current;
        manager.RestoreCheck(entry);
        Assert.AreSame(before, results.Current);
        phase = "credits";
        manager.RestoreCheck(entry);
        Assert.AreEqual("credits", results.Current.Report.EndingPhase);
    }

    [Test]
    public void TitleConfirmsOnlyDisplayedResultAndRejectsDuplicateChoices()
    {
        var results = new RunResultManager();
        var server = new Confirmation();
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, server, _ => null);
        var actions = new ChooseRunResultUseCase(manager);
        int titles = 0;
        string failed = null;
        actions.ReturnedToTitle += () => titles++;
        actions.Failed += id => failed = id;
        results.Restore(Finished("old"));
        actions.Title("unrelated");
        Assert.IsNull(server.Requested);
        actions.Title("old");
        actions.Retry("old");
        Assert.AreEqual("old", server.Requested);
        Assert.IsNotNull(results.Current);
        server.Pending.TrySetResult(new RpcResponseDto<RunEntryDto> { Success = false });
        Assert.AreEqual("old", failed);
        Assert.AreEqual(0, titles);
        Assert.IsNotNull(results.Current);
        server.Pending = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
        actions.Title("old");
        server.Pending.TrySetResult(new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            Result = new RunEntryDto { Run = new RunSummaryDto { RunId = "old", Status = "game_over" } }
        });
        Assert.IsNull(results.Current);
        Assert.AreEqual(1, titles);
        Assert.AreEqual(0, _repository.Starts);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RetryStartsOnceAndRecoversLostReplyWithCheckAndResume(bool lost)
    {
        var results = new RunResultManager();
        var server = new Confirmation();
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, server, _ => null);
        results.Restore(Finished("old"));
        _repository.LoseStart = lost;
        Assert.IsTrue(manager.ChooseAsync("old", true).GetAwaiter().GetResult());
        Assert.IsNull(server.Requested);
        Assert.AreEqual(1, _repository.Starts);
        Assert.IsNull(_repository.ReplacedRunId);
        Assert.IsNull(results.Current);
        Assert.IsTrue(_runManager.IsPlaying);
        CollectionAssert.AreEqual(lost ? new[] { "check", "resume" } : Array.Empty<string>(), _repository.Modes);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LostConfirmationRequiresMatchingCheck(bool confirmed)
    {
        var results = new RunResultManager();
        var server = new Confirmation();
        var report = Finished("run");
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, server, _ => report);
        _repository.Status = "game_over";
        Run(new CheckRunUseCase(_runManager, manager).ExecuteAsync());
        Assert.AreSame(report, results.Current.Report);
        var pending = manager.ChooseAsync("run", false);
        if (confirmed)
        {
            report = null;
        }
        server.Pending.TrySetException(new RequestAbandonedException(new TimeoutException()));
        Assert.AreEqual(confirmed, pending.GetAwaiter().GetResult());
        Assert.AreEqual(confirmed, results.Current == null);
        CollectionAssert.AreEqual(new[] { "check", "check" }, _repository.Modes);
        Assert.AreEqual(0, _repository.Starts);
    }

    [Test]
    public void StaleResultCannotReplaceAnExistingRun()
    {
        var results = new RunResultManager();
        var manager = new RunResultChoiceManager(results, _runManager, _runVersion, new Confirmation(), _ => Finished("old"));
        manager.ReceiveEnd("old", new RunEntryDto());
        Run(_runManager.CheckAsync());
        Assert.IsFalse(manager.ChooseAsync("old", true).GetAwaiter().GetResult());
        Assert.AreEqual(0, _repository.Starts);
        Assert.IsNotNull(results.Current);
    }

    [Test]
    public void 행동의_응답에서만_회차_결과를_꺼낸다()
    {
        string report = JsonSerializer.Serialize(Finished("run"));
        RpcResponseDto<EnhanceResultDto> ended = RpcResponseReader.Read<EnhanceResultDto>(
            $@"{{""success"":true,""result"":{{""level_after"":12,""run_result"":{report}}}}}");
        Assert.That(ended.Result.LevelAfter, Is.EqualTo(12));
        Assert.That(ended.RunResult.RunId, Is.EqualTo("run"));

        Assert.That(RpcResponseReader.Read<RunEntryDto>(@"{""result"":{""run_result"":null}}").RunResult, Is.Null);
        Assert.That(RpcResponseReader.Read<RunEntryDto>(@"{""success"":false,""result"":null}").RunResult, Is.Null);
        Assert.That(
            RpcResponseReader.Read<RunEntryDto>($@"{{""result"":{{""run_result"":{report}}}}}").Result.RunResult.RunId,
            Is.EqualTo("run"));
    }

    [Test]
    public void 받은_결과는_회차에서_나올_때_한_번만_넘긴다()
    {
        var results = new RunResultManager();
        var end = new RunEndManager(_gameRequestManager, _runManager, results);
        var watch = new WatchRunUseCase(_runManager, results, null, _gameRequestManager);
        bool hadResult = false;
        _runManager.Left += () => hadResult = watch.HasResult;
        Run(_runManager.ResumeAsync());
        end.Keep("run", Finished("run"));
        Assert.That(watch.HasResult, Is.False);

        _runManager.Leave();
        Assert.That(hadResult, Is.True);
        Assert.That(watch.IsEnding, Is.False);

        // 같은 결과를 다음 회차에서 다시 열지 않는다.
        watch.CloseResult();
        Run(_runManager.ResumeAsync());
        _runManager.Leave();
        Assert.That(watch.HasResult, Is.False);
    }

    [Test]
    public void 방금_클리어한_결과는_엔딩부터_보여_준다()
    {
        var results = new RunResultManager();
        var end = new RunEndManager(_gameRequestManager, _runManager, results);
        var watch = new WatchRunUseCase(_runManager, results, null, _gameRequestManager);
        RunResultDto report = Finished("run");
        report.Status = "cleared";
        report.EndingPhase = "birth";
        Run(_runManager.ResumeAsync());
        end.Keep("run", report);
        _runManager.Leave();
        Assert.That(watch.IsEnding, Is.True);
    }

    [Test]
    public void 엔딩_중_로그인이_풀리면_타이틀을_열기_전에_결과를_닫는다()
    {
        var results = new RunResultManager();
        var watch = new WatchRunUseCase(_runManager, results, new AuthManager(null, null, null), _gameRequestManager);
        RunResultDto report = Finished("run");
        report.Status = "cleared";
        report.EndingPhase = "ending";
        results.Restore(report);
        var order = new List<string>();
        results.Changed += () => order.Add("닫힘");
        watch.SessionLost += () => order.Add("타이틀");

        var interrupt = typeof(GameRequestManager).GetMethod(
            "Interrupt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        interrupt.Invoke(_gameRequestManager, null);
        interrupt.Invoke(_gameRequestManager, null);
        Assert.That(order, Is.EqualTo(new[] { "닫힘", "타이틀" }));

        // 다시 로그인해 조회하면 서버에 남은 엔딩을 이어서 본다.
        results.Restore(report);
        Assert.That(watch.IsEnding, Is.True);
    }

    private sealed class Confirmation : GameFlowRepository
    {
        public Confirmation() : base(null) { }

        public string Requested { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> Pending { get; set; } = new();

        public override UniTask<RpcResponseDto<RunEntryDto>> ConfirmResultAsync(string runId)
        {
            Requested = runId;
            return Pending.Task;
        }
    }

    private static void Run(UniTask task)
    {
        task.GetAwaiter().GetResult();
    }

    private static void Run<T>(UniTask<T> task)
    {
        task.GetAwaiter().GetResult();
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private class FakeRepository : RunRepository
    {
        public FakeRepository() : base(null)
        {
        }

        public string BalanceVersionId { get; set; }
        public string Status { get; set; } = "in_progress";
        public string ErrorCode { get; set; }
        public bool HasSave { get; set; } = true;
        public long SaveVersion { get; set; } = 5;
        public string ReplacedRunId { get; private set; }
        public bool LoseStart { get; set; }
        public int Starts { get; private set; }
        public string ExecutionId { get; private set; }
        public List<string> Modes { get; } = new();

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            Starts++;
            ReplacedRunId = replaced?.RunId;
            Status = "in_progress";
            if (LoseStart)
            {
                return UniTask.FromException<RpcResponseDto<RunEntryDto>>(new RequestAbandonedException(new TimeoutException()));
            }
            return Respond(executionId);
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            Modes.Add(mode);
            return Respond(executionId);
        }

        private UniTask<RpcResponseDto<RunEntryDto>> Respond(string executionId)
        {
            ExecutionId = executionId;
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = ErrorCode == null,
                ErrorCode = ErrorCode,
                SaveVersion = SaveVersion,
                Result = new RunEntryDto
                {
                    Run = HasSave
                        ? new RunSummaryDto { RunId = "run", Status = Status, BalanceVersionId = BalanceVersionId }
                        : null
                },
                StateChanges = Parse($@"{{""storage"":[null,null,null,null,null],
                    ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":3}},
                    ""buffs"":[],""run"":{{""forge_stage"":3}}}}")
            });
        }
    }
}
