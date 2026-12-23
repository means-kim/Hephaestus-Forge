using System.Text.Json;
using NUnit.Framework;

public class SaveRelicRecoveryTests
{
    private const string First = "00000000-0000-0000-0000-000000000001";
    private const string Second = "00000000-0000-0000-0000-000000000002";

    [TestCase(0, "R15", Second)]
    [TestCase(4, "R12", Second)]
    [TestCase(4, "R15", First)]
    [TestCase(-1, "R15", Second)]
    [TestCase(5, "R15", Second)]
    [TestCase(4, "R15", null)]
    [TestCase(4, "R15", "bad")]
    [TestCase(4, " ", Second)]
    public void RejectInvalidSlotsBeforeRecoveryNotice(int slot, string relic, string instance)
    {
        var screen = CreateScreen();
        var reply = Load(slot, relic, instance);
        Assert.AreEqual(SaveRecoveryDecision.Stop, screen.HandleAsync(reply, false).GetAwaiter().GetResult());

        reply.Result.SaveRecovered = true;
        var recovery = screen.HandleAsync(reply, true);
        Assert.IsTrue(recovery.GetAwaiter().IsCompleted);
        Assert.AreEqual(SaveRecoveryDecision.Stop, recovery.GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, screen.State);
    }

    [Test]
    public void ConfirmSparseRelicsOnceWithoutSpendingFreeStock()
    {
        var screen = CreateScreen();
        var reply = Load(4, "R15", Second);
        reply.Result.SaveRecovered = true;
        var recovery = screen.HandleAsync(reply, true);
        Assert.AreEqual(SaveScreenState.Recovered, screen.State);
        Assert.IsFalse(recovery.GetAwaiter().IsCompleted);
        screen.Confirm();
        Assert.AreEqual(SaveRecoveryDecision.Normal, recovery.GetAwaiter().GetResult());
        var changes = reply.StateChanges.Deserialize<RelicChangesDto>();
        Assert.AreEqual(4, changes.Relics[1].SlotIndex);
        Assert.AreEqual(2, changes.Relics[0].FreeStock);
        Assert.AreEqual(1, changes.Relics[0].TriggerProgress);
        Assert.AreEqual(SaveRecoveryDecision.Stop, screen.HandleAsync(reply, true).GetAwaiter().GetResult());
    }

    [TestCase("[]", true)]
    [TestCase("null", false)]
    [TestCase("[null]", false)]
    [TestCase("[{}]", false)]
    public void DistinguishEmptySlotsFromCorruptData(string relics, bool valid)
    {
        var reply = Load(4, "R15", Second);
        reply.StateChanges = JsonSerializer.Deserialize<JsonElement>("{\"relics\":" + relics + "}");
        var expected = valid ? SaveRecoveryDecision.Normal : SaveRecoveryDecision.Stop;
        Assert.AreEqual(expected, CreateScreen().HandleAsync(reply, false).GetAwaiter().GetResult());
    }

    private static SaveScreenManager CreateScreen() =>
        new(null, new RequestStatusManager(), new RunVersion(), () => "session", () => true, () => 0);

    private static RpcResponseDto<RunEntryDto> Load(int slot, string relic, string instance)
    {
        var items = new[]
        {
            new UserRelicDto { SlotIndex = 0, RelicId = "R12", InstanceId = First, FreeStock = 2, TriggerProgress = 1 },
            new UserRelicDto { SlotIndex = slot, RelicId = relic, InstanceId = instance }
        };
        return new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            RequestId = "resume",
            SaveVersion = 7,
            Result = new RunEntryDto
            {
                Run = new RunSummaryDto { RunId = "A", Status = "in_progress", BalanceVersionId = "rules" }
            },
            StateChanges = JsonSerializer.SerializeToElement(new { relics = items })
        };
    }
}
