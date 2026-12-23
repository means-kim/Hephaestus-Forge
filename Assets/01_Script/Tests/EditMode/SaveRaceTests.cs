using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

public class SaveRaceTests
{
    [TestCase("B", 1)]
    [TestCase("A", 9)]
    public void SupersededRecoveryStopsAtConfirmation(string run, long version)
    {
        var saved = new RunVersion();
        saved.Start("A", 7);
        var screen = new SaveScreenManager(null, new RequestStatusManager(), saved,
            () => "same", () => false, () => 0);
        var reply = new RpcResponseDto<RunEntryDto>
        {
            Success = true,
            RequestId = "restore",
            SaveVersion = 8,
            Result = new RunEntryDto { SaveRecovered = true }
        };
        var pending = screen.HandleAsync(reply, true);
        Assert.AreEqual(SaveScreenState.Recovered, screen.State);
        saved.Start(run, version);
        screen.Confirm();
        Assert.AreEqual(SaveRecoveryDecision.Stop, pending.GetAwaiter().GetResult());
        Assert.AreEqual(SaveScreenState.Closed, screen.State);
        Assert.AreEqual(run, saved.RunId);
        Assert.AreEqual(version, saved.SaveVersion);
    }

    [UnityTest]
    public IEnumerator RetryOverlapsAwaySave([Values] bool nextRun) => UniTask.ToCoroutine(async () =>
    {
        var status = new RequestStatusManager();
        var manager = new RequestManager(status);
        var auth = new AuthManager(new Session(), null, manager);
        typeof(AuthManager).GetProperty(nameof(AuthManager.Player))
            .SetValue(auth, new PlayerStateDto { SessionId = "same" });
        var version = new RunVersion();
        version.Start("A", 7);
        var rpc = new DelayedRpc();
        var requests = new GameRequestManager(rpc, auth, manager, version);
        var currency = new CurrencyManager(null);
        var equipment = new EquipmentManager(null);
        var sold = Guid.NewGuid();
        var current = Guid.NewGuid();
        var initial = Snapshot(50, sold);
        currency.ApplyStateChanges(initial);
        equipment.ApplyStateChanges(initial);
        int applied = 0;
        int ended = 0;
        requests.StateChangesReceived += changes =>
        {
            applied++;
            currency.ApplyStateChanges(changes);
            equipment.ApplyStateChanges(changes);
        };
        requests.RunEnded += (_, _) => ended++;

        // 최초 응답 유실 후 수동 재시도 대기 중 탭 이탈 저장이 겹친다.
        var payload = new Dictionary<string, Guid> { { "equipment_id", sold } };
        var action = requests.SendAsync<JsonElement>("sell_equipment", payload);
        Assert.AreEqual(RequestStatus.Failed, status.Status);
        payload["equipment_id"] = current;
        var away = new PlayStateRepository(requests).SaveAsync(new PlayStateDto
        {
            PlayTime = new PlayTimeDto { ElapsedMs = 5000 }
        });
        status.ChooseRetry(true);
        Assert.AreEqual(2, rpc.Sales.Count);
        Assert.AreEqual(rpc.Sales[0].RequestId, rpc.Sales[1].RequestId);
        Assert.AreEqual(rpc.Sales[0].Payload.GetRawText(), rpc.Sales[1].Payload.GetRawText());
        Assert.AreEqual("A", rpc.Sales[1].RunId);
        Assert.AreEqual(7, rpc.Sales[1].ExpectedVersion);
        Assert.AreEqual(sold, rpc.Sales[1].Payload.GetProperty("equipment_id").GetGuid());
        Assert.AreNotEqual(rpc.Sales[0].RequestId, rpc.Away.RequestId);
        Assert.IsNull(rpc.Away.ExpectedVersion);
        Assert.IsFalse(rpc.Away.Payload.TryGetProperty("suspend", out _));

        if (nextRun)
        {
            version.Start("B", 1);
            var next = Snapshot(70, current);
            currency.ApplyStateChanges(next);
            equipment.ApplyStateChanges(next);
        }
        var replacement = Guid.NewGuid();
        rpc.SaleReply.TrySetResult(new RpcResponseDto<JsonElement>
        {
            Success = true,
            RequestId = rpc.Sales[0].RequestId,
            SaveVersion = 8,
            StateChanges = Snapshot(150, replacement),
            RunResult = nextRun ? new RunResultDto() : null
        });
        Assert.AreEqual(nextRun, await action == null);
        rpc.AwayReply.TrySetResult(new RpcResponseDto<JsonElement>
        {
            Success = true,
            RequestId = rpc.Away.RequestId,
            StateChanges = Snapshot(0, sold)
        });
        await away;
        Assert.AreEqual(nextRun ? "B" : "A", version.RunId);
        Assert.AreEqual(nextRun ? 1 : 8, version.SaveVersion);
        Assert.AreEqual(nextRun ? 70 : 150, currency.Balance.Gold);
        Assert.AreEqual(nextRun ? current : replacement, equipment.Active.InstanceId);
        Assert.AreEqual(nextRun ? 0 : 1, applied);
        Assert.AreEqual(0, ended);
        Assert.AreEqual(RequestStatus.Idle, status.Status);
    });

    private static JsonElement Snapshot(long gold, Guid instance)
    {
        return JsonSerializer.SerializeToElement(new
        {
            currency = new { gold, run_stats = new { }, lifetime_stats = new { } },
            active_equipment = new { instance_id = instance, current_level = 3 },
            storage = new EquipmentInstanceDto[5]
        });
    }

    private sealed class Session : AuthRepository
    {
        public Session() : base(null)
        {
        }

        public override DateTime? SessionExpiresAt => null;
    }

    private sealed class DelayedRpc : GameRpcRepository
    {
        public DelayedRpc() : base(null)
        {
        }

        public List<RpcRequestDto> Sales { get; } = new();
        public RpcRequestDto Away { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<JsonElement>> SaleReply { get; } = new();
        public UniTaskCompletionSource<RpcResponseDto<JsonElement>> AwayReply { get; } = new();

        public override UniTask<RpcResponseDto<T>> CallAsync<T>(string rpcName, RpcRequestDto request)
        {
            if (rpcName == "update_play_state")
            {
                Away = request;
                return (UniTask<RpcResponseDto<T>>)(object)AwayReply.Task;
            }
            Assert.AreEqual("sell_equipment", rpcName);
            Sales.Add(request);
            if (Sales.Count == 1)
            {
                throw new RequestFailedException(RequestFailure.Unexpected, null);
            }
            return (UniTask<RpcResponseDto<T>>)(object)SaleReply.Task;
        }
    }
}
