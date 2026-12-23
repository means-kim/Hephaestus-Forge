using NUnit.Framework;

public class SaveLoadVersionTests
{
    [TestCase("A", 7, false)]
    [TestCase("A", 8, false)]
    [TestCase("B", 7, false)]
    [TestCase("B", 8, true)]
    [TestCase("B", 9, true)]
    [TestCase("C", 9, true)]
    public void CompareWithTitleBeforeApplyingOrOfferingRecovery(string run, int version, bool allowed)
    {
        var saved = new RunVersion();
        saved.Start("B", 8);
        var screen = new SaveScreenManager(null, new RequestStatusManager(), saved,
            () => "session", () => false, () => 0);
        var response = new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            RequestId = "load",
            SaveVersion = version,
            Result = new RunEntryDto
            {
                Run = new RunSummaryDto { RunId = run, BalanceVersionId = "rules", Status = "in_progress" }
            }
        };

        var expected = allowed ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop;
        Assert.AreEqual(expected, screen.HandleAsync(response, false).GetAwaiter().GetResult());
        response.Result.SaveRecovered = true;
        var pending = screen.HandleAsync(response, true);
        Assert.AreEqual(allowed ? SaveScreenState.Recovered : SaveScreenState.Closed, screen.State);
        screen.Confirm();
        Assert.AreEqual(expected, pending.GetAwaiter().GetResult());
        Assert.AreEqual("B", saved.RunId);
        Assert.AreEqual(8, saved.SaveVersion);
    }
}
