using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class SaveExecutionTests
{
    [Test]
    public void RecreatingRunManagerKeepsExecutionAcrossTitleChecks()
    {
        var repository = new Checks();
        string Check()
        {
            var status = new RequestStatusManager();
            var version = new RunVersion();
            var requests = new GameRequestManager(null, null, null, version);
            var buffs = new BuffManager(status, new BuffTimer(() => 0));
            var runs = new RunManager(repository, version, null, requests, status, buffs, null, null);
            runs.CheckAsync().GetAwaiter().GetResult();
            return repository.ExecutionId;
        }

        string first = Check();
        Assert.IsTrue(Guid.TryParse(first, out _));
        Assert.AreEqual(first, Check());
    }

    private sealed class Checks : RunRepository
    {
        public Checks() : base(null) { }
        public string ExecutionId { get; private set; }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            ExecutionId = executionId;
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto> { Success = true, Result = new RunEntryDto() });
        }
    }
}
