using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class SaveExitChangesTests
{
    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public void ExitWaitsForChangesMadeDuringSave(bool title, bool success)
    {
        var data = EquipmentTestData.CreateMasterData();
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var currency = new CurrencyManager(data);
        var equipment = new EquipmentManager(data);
        var state = new RunStateManager(currency, equipment, null, null, buffs, null);
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        var enhance = new EnhanceManager(null, data, requests, status, currency, equipment, buffs, null, state, () => 0);
        var runs = new RunManager(new Runs(data.Rules.VersionId), version, data, requests, status, buffs, enhance, state);
        var tutorial = new TutorialManager(buffs);
        runs.Left += tutorial.Leave;
        var saves = new Saves();
        var time = new PlayTimeManager(saves, runs, buffs, status, new PausableClock(() => 0), tutorial);
        var pause = new PauseRunManager(runs, status, time, () => false);
        runs.ResumeAsync().GetAwaiter().GetResult();
        tutorial.Load(new TutorialHistoryDto { FirstCompleted = true });
        if (title)
        {
            pause.Pause();
            pause.SaveAndLeaveAsync().Forget();
        }
        else
        {
            pause.SetAway(true);
            pause.SetAway(false);
        }

        tutorial.Observe(TutorialTrigger.Ether, 0);
        Assert.AreEqual(1, saves.Sent.Count);
        saves.First.TrySetResult(true);
        Assert.AreEqual(2, saves.Sent.Count);
        Assert.IsTrue(runs.IsPlaying);
        Assert.AreEqual(title, saves.Sent[0].Suspend);
        Assert.IsFalse(saves.Sent[1].Suspend);
        Assert.IsNull(saves.Sent[1].PlayTime);
        CollectionAssert.AreEqual(new[] { "T07" }, saves.Sent[1].Tutorial.Pending);
        saves.Second.TrySetResult(success);
        Assert.AreEqual(2, saves.Sent.Count);
        Assert.AreEqual(!title || !success, runs.IsPlaying);
        Assert.AreEqual(success, tutorial.Changes(out _) == null);
        if (!success)
        {
            Assert.AreEqual(PauseState.Failed, pause.State);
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
        public Runs(string rules) : base(null) => _rules = rules;

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            var run = new RunSummaryDto { RunId = "run", BalanceVersionId = _rules, Status = "in_progress" };
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 1,
                Result = new RunEntryDto { Run = run },
                StateChanges = JsonSerializer.Deserialize<JsonElement>("{}")
            });
        }
    }
}
