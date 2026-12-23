using System;
using System.Text.Json;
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
