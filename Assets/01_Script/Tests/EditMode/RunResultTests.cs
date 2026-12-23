using System;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class RunResultTests
{
    private static RunResultDto Report()
    {
        const string Json = @"{
            ""run_id"":""one"", ""status"":""cleared"", ""ending_phase"":""result"",
            ""elapsed_ms"":85000, ""clear_ms"":80000,
            ""statistics"":{""attempt_count"":125,""success_count"":90,""final_attempt_count"":2,
                ""final_destruction_count"":1,""protection_count"":3,""run_gold_earned"":5000000000},
            ""initial_growth"":{""gold_bonus"":50,""rare_bonus"":0.012,""registered"":54,""completed_categories"":[""buff""]},
            ""final_state"":{
                ""highest_level"":100,""level"":100,""equipment_id"":""EQ-021"",
                ""new_records"":[""highest_level""],""statistics"":{""total_attempts"":900},
                ""active_synergies"":[""S01""],""relics"":[{""slot_index"":0,""relic_id"":""R01""}],
                ""codex_growth"":{""gold_bonus"":350,""rare_bonus"":0.017,""registered"":55,""target"":55,
                    ""completed_categories"":[""equipment"",""buff""],""is_complete"":true}
            }
        }";
        return JsonSerializer.Deserialize<RunResultDto>(Json);
    }

    private static RunResultDto At(string phase, string id = "one")
    {
        var report = Report();
        report.RunId = id;
        report.EndingPhase = phase;
        return report;
    }

    private class ProgressRepository : EndingProgressRepository
    {
        public readonly List<string> Sent = new();
        public UniTaskCompletionSource<RpcResponseDto<EndingProgressDto>> Pending;
        public bool Reject;

        public ProgressRepository() : base(null) { }

        public override UniTask<RpcResponseDto<EndingProgressDto>> SaveAsync(string runId, string phase)
        {
            Sent.Add(phase);
            if (Pending != null)
            {
                var task = Pending.Task;
                Pending = null;
                return task;
            }
            return UniTask.FromResult(Reply(At(phase, runId), !Reject));
        }

        public static RpcResponseDto<EndingProgressDto> Reply(RunResultDto report, bool success = true)
        {
            return new RpcResponseDto<EndingProgressDto>
            {
                Success = success,
                Result = new EndingProgressDto { Report = report }
            };
        }
    }

    // FLW-61. 첫 회차 성공도 유효하며 평균 목표인 2~3회에 엔딩을 강제하지 않는다.
    [TestCase(1)]
    [TestCase(4)]
    public void 첫_클리어_전까지는_회차_수와_관계없이_엔딩을_열지_않는다(int firstClear)
    {
        var results = new RunResultManager();
        var advance = new AdvanceEndingUseCase(new EndingProgressManager(results, new ProgressRepository()));
        for (int run = 1; run <= firstClear; run++)
        {
            bool cleared = run == firstClear;
            string id = $"run-{run}";
            var report = new RunResultDto
            {
                RunId = id,
                Status = cleared ? "cleared" : "game_over",
                EndingPhase = cleared ? "birth" : "result",
                ElapsedMs = 280800,
                ClearMs = cleared ? 275800L : null,
                InitialGrowth = new CodexGrowthDto(),
                Statistics = new RunStatisticsDto { AttemptCount = 120 },
                FinalState = new RunFinalStateDto
                {
                    HighestLevel = cleared ? 100 : 70,
                    CodexGrowth = new CodexGrowthDto { Target = 55, Registered = run },
                    Statistics = new RunLifetimeDto
                    {
                        TotalRuns = run,
                        TotalGameOvers = cleared ? run - 1 : run,
                        TotalClears = cleared ? 1 : 0,
                        TotalAttempts = 120 * run,
                        TotalPlayMs = 280800 * run
                    }
                }
            };

            Assert.IsTrue(results.Receive(id, report));
            if (!cleared)
            {
                Assert.IsNull(advance.Playback());
                Assert.IsTrue(results.Current.CanChoose);
                results.Acknowledge(id);
            }
        }

        var ending = advance.Playback();
        Assert.IsNotNull(ending);
        Assert.AreEqual($"run-{firstClear}", ending.RunId);
        Assert.AreEqual("birth", ending.Phase);
        Assert.IsFalse(results.Current.CanChoose);
        Assert.AreEqual(280800 * firstClear, ending.TotalPlayMs);
        Assert.AreEqual(280800, results.Current.ElapsedMs);
        Assert.AreEqual(275800, results.Current.Report.ClearMs);
    }

    [TestCase("birth")]
    [TestCase("ending")]
    [TestCase("credits")]
    public void PlaybackUsesLifetimeTotalsAndDoesNotResaveEntry(string phase)
    {
        var results = new RunResultManager();
        var report = At(phase);
        report.FinalState.Statistics.TotalDestructions = 34;
        report.FinalState.Statistics.TotalPlayMs = 123456;
        results.Restore(report);
        var repository = new ProgressRepository();
        var progress = new EndingProgressManager(results, repository);
        var playback = new AdvanceEndingUseCase(progress).Playback();
        Assert.AreEqual(phase, playback.Phase);
        Assert.AreEqual(900, playback.Attempts);
        Assert.AreEqual(34, playback.Destroyed);
        Assert.AreEqual(123456, playback.TotalPlayMs);
        Assert.AreEqual(100m, playback.CollectionPercent);
        Assert.IsTrue(playback.Full);
        progress.AdvanceAsync("one", phase).GetAwaiter().GetResult();
        Assert.IsEmpty(repository.Sent);
    }

    [Test]
    public void FastPlaybackWaitsForEarlierSavesBeforeShowingResult()
    {
        var results = new RunResultManager();
        results.Restore(At("birth"));
        var pending = new UniTaskCompletionSource<RpcResponseDto<EndingProgressDto>>();
        var repository = new ProgressRepository { Pending = pending };
        var progress = new EndingProgressManager(results, repository);
        var task = progress.AdvanceAsync("one", "ending");
        progress.AdvanceAsync("one", "credits").GetAwaiter().GetResult();
        progress.AdvanceAsync("one", "result").GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "ending" }, repository.Sent);
        Assert.IsFalse(results.Current.CanChoose);
        pending.TrySetResult(ProgressRepository.Reply(At("ending")));
        task.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "ending", "credits", "result" }, repository.Sent);
        Assert.IsTrue(results.Current.CanChoose);
        Assert.IsNull(progress.Playback());
    }

    [Test]
    public void RejectedSaveKeepsLastPhaseUntilRetry()
    {
        var results = new RunResultManager();
        results.Restore(At("ending"));
        var repository = new ProgressRepository { Reject = true };
        var progress = new EndingProgressManager(results, repository);
        string retry = null;
        progress.Failed += (_, phase) => retry = phase;
        progress.AdvanceAsync("one", "result").GetAwaiter().GetResult();
        Assert.AreEqual("result", retry);
        Assert.AreEqual("ending", results.Current.Report.EndingPhase);
        repository.Reject = false;
        progress.AdvanceAsync("one", retry).GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "credits", "credits", "result" }, repository.Sent);
        Assert.IsTrue(results.Current.CanChoose);
    }

    [Test]
    public void LogoutThenSameCreditsCheckCanFinishWithoutAcceptingOldSave()
    {
        var results = new RunResultManager();
        var choices = new RunResultChoiceManager(results, null, null, null, entry => entry.RunResult);
        var old = new UniTaskCompletionSource<RpcResponseDto<EndingProgressDto>>();
        var repository = new ProgressRepository { Pending = old };
        var progress = new EndingProgressManager(results, repository);
        results.Restore(At("credits"));
        var saving = progress.AdvanceAsync("one", "result");
        results.Restore(null);
        Assert.IsFalse(results.Receive("one", At("result")));
        choices.RestoreCheck(new RunEntryDto
        {
            Run = new RunSummaryDto { RunId = "one" },
            RunResult = At("credits")
        });
        old.TrySetResult(ProgressRepository.Reply(At("result")));
        saving.GetAwaiter().GetResult();
        Assert.AreEqual("credits", results.Current.Report.EndingPhase);
        progress.AdvanceAsync("one", "result").GetAwaiter().GetResult();
        Assert.IsTrue(results.Current.CanChoose);
        CollectionAssert.AreEqual(new[] { "result", "result" }, repository.Sent);
        results.Acknowledge("one");
        Assert.IsFalse(results.Receive("one", At("result")));
        Assert.IsNull(results.Current);
    }

    [Test]
    public void LateEndingSaveCannotAdvanceReplacementRun()
    {
        var results = new RunResultManager();
        results.Restore(At("ending"));
        var pending = new UniTaskCompletionSource<RpcResponseDto<EndingProgressDto>>();
        var repository = new ProgressRepository { Pending = pending };
        var progress = new EndingProgressManager(results, repository);
        var task = progress.AdvanceAsync("one", "result");
        results.Restore(At("birth", "two"));
        progress.AdvanceAsync("two", "ending").GetAwaiter().GetResult();
        pending.TrySetResult(ProgressRepository.Reply(At("credits")));
        task.GetAwaiter().GetResult();
        Assert.AreEqual("two", results.Current.Report.RunId);
        Assert.AreEqual("ending", results.Current.Report.EndingPhase);
        CollectionAssert.AreEqual(new[] { "credits", "ending" }, repository.Sent);
    }

    [Test]
    public void SummaryUsesFrozenRunValuesAndDefaultsMissingCountersToZero()
    {
        var manager = new RunResultManager();
        var read = new GetRunResultUseCase(manager);
        manager.Restore(Report());
        var summary = read.Execute();
        Assert.AreEqual(100, summary.HighestLevel);
        Assert.AreEqual(85000, summary.ElapsedMs);
        Assert.AreEqual(80000, summary.Report.ClearMs);
        Assert.AreEqual(125, summary.Attempts);
        Assert.AreEqual(900, summary.Report.FinalState.Statistics.TotalAttempts);
        Assert.AreEqual(5000000000L, summary.Report.Statistics.RunGoldEarned);
        Assert.AreEqual(0, summary.Report.Statistics.SlipCount);
        Assert.AreEqual(3, summary.Report.Statistics.ProtectionCount);
        Assert.AreEqual(1, summary.Report.Statistics.FinalDestructionCount);
        Assert.AreEqual("R01", summary.Report.FinalState.Relics[0].RelicId);
        Assert.AreEqual("S01", summary.Report.FinalState.ActiveSynergies[0]);
        Assert.AreEqual(50m, summary.Gold.Before);
        Assert.AreEqual(300m, summary.Gold.Increase);
        Assert.AreEqual(350m, summary.Gold.Next);
        Assert.AreEqual(0.5m, summary.RarePoints.Increase);
        Assert.AreEqual(1, summary.NewEntries);
        Assert.AreEqual(100m, summary.CollectionPercent);
        Assert.IsTrue(summary.CompletedCodex);
        CollectionAssert.AreEqual(new[] { "equipment" }, summary.NewCategories);
    }

    [Test]
    public void OnlyResultCanBeAcknowledgedAndLateRepliesCannotReopenIt()
    {
        var manager = new RunResultManager();
        int changes = 0;
        manager.Changed += () => changes++;
        foreach (string phase in new[] { "birth", "ending", "credits" })
        {
            var report = Report();
            report.EndingPhase = phase;
            Assert.IsTrue(manager.Receive("one", report));
            Assert.IsFalse(manager.Current.CanChoose);
            manager.Acknowledge("one");
            Assert.IsNotNull(manager.Current);
        }
        Assert.IsFalse(manager.Receive("other", Report()));
        Assert.IsTrue(manager.Receive("one", Report()));
        var late = Report();
        late.EndingPhase = "ending";
        Assert.IsFalse(manager.Receive("one", late));
        Assert.IsFalse(manager.Receive("one", Report()));
        manager.Acknowledge("other");
        Assert.IsTrue(manager.Current.CanChoose);
        manager.Acknowledge("one");
        Assert.IsFalse(manager.Receive("one", Report()));
        Assert.IsNull(manager.Current);
        Assert.AreEqual(5, changes);
    }

    [TestCase("abandoned")]
    [TestCase("game_over")]
    public void CheckRestoresUnconfirmedResultAndClearsAfterConfirmation(string status)
    {
        var manager = new RunResultManager();
        var report = Report();
        report.Status = status;
        report.ClearMs = null;
        report.FinalState.Level = 0;
        report.FinalState.HighestLevel = 45;
        manager.Restore(report);
        Assert.IsNull(manager.Current.Report.ClearMs);
        Assert.AreEqual(45, manager.Current.HighestLevel);
        var invalid = Report();
        invalid.Status = "replaced";
        Assert.Throws<ArgumentException>(() => manager.Restore(invalid));
        Assert.AreSame(report, manager.Current.Report);
        manager.Restore(null);
        Assert.IsNull(manager.Current);
    }
}
