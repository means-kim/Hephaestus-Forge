using NUnit.Framework;

public class SaveResultPhaseTests
{
    [TestCase("cleared", "birth", false)]
    [TestCase("cleared", "ending", true)]
    [TestCase("cleared", "credits", true)]
    [TestCase("cleared", "result", true)]
    [TestCase("cleared", "confirmed", false)]
    [TestCase("cleared", null, false)]
    [TestCase("cleared", "unknown", false)]
    [TestCase("game_over", "credits", false)]
    [TestCase("game_over", "result", true)]
    [TestCase("abandoned", "ending", false)]
    public void LoadAcceptsOnlyResumableReports(string status, string phase, bool allowed)
    {
        var manager = new SaveScreenManager(null, new RequestStatusManager(), new RunVersion(),
            () => "session", () => true, () => 0);
        var response = new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            RequestId = "load",
            SaveVersion = 1,
            Result = new RunEntryDto
            {
                Run = new RunSummaryDto { RunId = "A", BalanceVersionId = "rules", Status = status },
                RunResult = new RunResultDto { RunId = "A", Status = status, EndingPhase = phase }
            }
        };

        var expected = allowed ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop;
        Assert.AreEqual(expected, manager.HandleAsync(response, false).GetAwaiter().GetResult());

        response.Result.SaveRecovered = true;
        var recovery = manager.HandleAsync(response, true);
        if (allowed)
        {
            Assert.AreEqual(SaveScreenState.Recovered, manager.State);
            manager.Confirm();
        }
        Assert.IsTrue(recovery.GetAwaiter().IsCompleted);
        Assert.AreEqual(expected, recovery.GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, manager.State);
    }
}
