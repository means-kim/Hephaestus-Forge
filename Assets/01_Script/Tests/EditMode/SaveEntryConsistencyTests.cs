using NUnit.Framework;

public class SaveEntryConsistencyTests
{
    [TestCase(null, "A", "rules", "in_progress", null, null, false)]
    [TestCase(0, "A", "rules", "in_progress", null, null, false)]
    [TestCase(1, " ", "rules", "in_progress", null, null, false)]
    [TestCase(1, "A", " ", "in_progress", null, null, false)]
    [TestCase(1, "A", "rules", "unknown", null, null, false)]
    [TestCase(null, null, null, null, "A", "cleared", false)]
    [TestCase(1, "A", "rules", "in_progress", "A", "in_progress", false)]
    [TestCase(1, "A", "rules", "cleared", "B", "cleared", false)]
    [TestCase(1, "A", "rules", "game_over", "A", "cleared", false)]
    [TestCase(null, null, null, null, null, null, true)]
    [TestCase(1, "A", "rules", "in_progress", null, null, true)]
    [TestCase(1, "A", "rules", "cleared", null, null, true)]
    [TestCase(1, "A", "rules", "abandoned", "A", "abandoned", true)]
    public void ValidateBeforeAdoptingSave(int? version, string id, string rules, string status,
        string reportId, string reportStatus, bool valid)
    {
        var manager = new SaveScreenManager(null, new RequestStatusManager(), new RunVersion(),
            () => "session", () => true, () => 0);
        var response = new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            RequestId = "load",
            SaveVersion = version,
            Result = new RunEntryDto
            {
                Run = id == null ? null : new RunSummaryDto
                {
                    RunId = id,
                    BalanceVersionId = rules,
                    Status = status
                },
                RunResult = reportId == null ? null : new RunResultDto
                {
                    RunId = reportId,
                    Status = reportStatus,
                    EndingPhase = "result"
                }
            }
        };

        var expected = valid ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop;
        Assert.AreEqual(expected, manager.HandleAsync(response, false).GetAwaiter().GetResult());
        if (!valid)
        {
            response.Result.SaveRecovered = true;
            var recovery = manager.HandleAsync(response, true);
            Assert.IsTrue(recovery.GetAwaiter().IsCompleted);
            Assert.AreEqual(SaveRecoveryDecision.Stop, recovery.GetAwaiter().GetResult());
            Assert.AreEqual(SaveScreenState.Closed, manager.State);
        }
    }
}
