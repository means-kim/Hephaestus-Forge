using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class SaveResetConflictTests
{
    [TestCase(RpcErrorCode.VersionConflict)]
    [TestCase(RpcErrorCode.RequestConflict)]
    public void ConflictBlocksAnotherHoldUntilLogin(string code)
    {
        var version = new RunVersion();
        version.Start("A", 7);
        int calls = 0;
        int logins = 0;
        double now = 0;
        var repository = new SaveResetRepository((rpc, run, expected, payload) =>
        {
            calls++;
            return UniTask.FromResult(new RpcResponseDto<SaveResetDto> { ErrorCode = code, SaveVersion = 8 });
        });
        string session = "session";
        var screen = new SaveScreenManager(repository, new RequestStatusManager(), version,
            () => session, () => true, () => now);
        screen.RequireLogin += () =>
        {
            logins++;
            session = null;
        };
        screen.Warn();
        screen.BeginHold();
        now = 3;
        screen.TickAsync().GetAwaiter().GetResult();
        Assert.Zero(logins);
        screen.Confirm();
        Assert.AreNotEqual(SaveScreenState.Closed, screen.State);
        screen.Confirm();
        screen.Warn();
        screen.BeginHold();
        now = 6;
        screen.TickAsync().GetAwaiter().GetResult();
        Assert.AreEqual(1, calls);
        Assert.AreEqual(1, logins);
        Assert.AreEqual(7, version.SaveVersion);

        screen.Disconnect();
        Assert.AreEqual(SaveScreenState.Closed, screen.State);
        session = "next";
        version.Start("B", 8);
        screen.Warn();
        Assert.AreEqual(SaveScreenState.Warning, screen.State);
        screen.Cancel();
        Assert.AreEqual(SaveScreenState.Closed, screen.State);
        Assert.AreEqual(1, calls);
    }
}
