using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public class GameFlowTests
{
    private const string Recoverable =
        @"{""status"":""recoverable"",""gold"":0,""cost"":10,""shortage"":10,""is_chance"":true,
        ""first_action"":{""type"":""refresh_shop"",""ether_cost"":1}}";

    private const string Exhausted =
        @"{""status"":""exhausted"",""gold"":0,""cost"":10,""shortage"":10,""is_chance"":false,""first_action"":null}";

    private RequestStatusManager _status;
    private RunStateManager _runState;
    private RunManager _runManager;
    private FakeRunRepository _runs;
    private FakeFlowRepository _repository;
    private GameFlowManager _flow;
    private double _nowMs;
    private BuffTimer _timer;
    private PlayTimeManager _time;
    private int _left;

    [SetUp]
    public void SetUp()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        _status = new RequestStatusManager();
        _nowMs = 0;
        _timer = new BuffTimer(() => _nowMs);
        var buffs = new BuffManager(_status, _timer);
        var equipment = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, relics);
        var shop = new ShopManager(null, masterData, _status, currency, relics, synergy, buffs);
        _runState = new RunStateManager(currency, equipment, relics, synergy, buffs, shop);
        var sell = new SellManager(null, masterData, _status, currency, equipment, relics, buffs, shop, _runState);
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        var enhance = new EnhanceManager(
            null, masterData, requests, _status, currency, equipment, buffs, sell, _runState, () => 0);
        _runs = new FakeRunRepository { BalanceVersionId = masterData.Rules.VersionId };
        _runManager = new RunManager(_runs, version, masterData, requests, _status, buffs, enhance, _runState);
        _repository = new FakeFlowRepository();
        _time = new PlayTimeManager(null, _runManager, buffs, _status, new PausableClock(() => _nowMs));
        _flow = new GameFlowManager(_repository, requests, _runManager, _runState, _status, _time);
        _left = 0;
        _runManager.Left += () => _left++;
    }

    [UnityTest]
    public IEnumerator 포기_확인창이_새_회생_판정과_재접속을_막지_않는다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Recoverable);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Recovery.prefab");
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var view = instance.GetComponent<RecoveryView>();
                view.Initialize(new GetRecoveryUseCase(_flow), new AbandonRunUseCase(_flow, _time), _status, null);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                void Invoke(string method) => typeof(RecoveryView).GetMethod(method, flags).Invoke(view, null);

                Invoke("Ask");
                Assert.IsTrue(_status.IsInputLocked);
                using (_status.LockInput())
                {
                    Receive(Ready(1000));
                    Invoke("LateUpdate");
                    Assert.IsTrue(_status.IsInputLocked);
                }
                Invoke("Ask");
                Assert.IsFalse(_status.IsInputLocked);
                await WaitAsync();
                Assert.IsTrue(_flow.Recovery.IsReady);
                Assert.IsFalse(_timer.IsPaused);

                Receive(Recoverable);
                await WaitAsync();
                var old = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
                _repository.PendingAbandon = old;
                Invoke("Ask");
                Invoke("Confirm");
                Assert.IsNotNull(_repository.Abandoned);
                _runManager.Leave();
                await EnterAsync(Recoverable);
                Invoke("Ask");
                Assert.IsTrue(_status.IsInputLocked);
                old.TrySetResult(new RpcResponseDto<RunEntryDto> { Success = true });
                Assert.IsTrue(view.DismissConfirmation());
                Invoke("LateUpdate");
                Assert.IsFalse(_status.IsInputLocked);
                Assert.IsTrue(_timer.IsPaused);
                Assert.AreEqual(1, _left);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        });
    }

    [UnityTest]
    public IEnumerator 회생_안내와_포기_확인은_전체_시간만_늘리고_다른_정지를_풀지_않는다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Recoverable);
            _timer.Sync(Guid.NewGuid(), 10000, 0);
            _nowMs += 3000;
            using (_status.LockInput())
            {
                _nowMs += 1000;
            }
            Assert.That(_time.Current.ElapsedMs, Is.EqualTo(4000));
            Assert.That(_time.Current.ActiveMs, Is.Zero);
            Assert.That(_timer.RemainingMs, Is.EqualTo(10000));

            Receive(Recoverable);
            await WaitAsync();
            using (_time.PauseBuffs())
            {
                Receive(Ready(1000));
                await WaitAsync();
                _nowMs += 500;
                Assert.That(_time.Current.ActiveMs, Is.Zero);
            }
            _nowMs += 250;
            Assert.That(_time.Current.ActiveMs, Is.EqualTo(250));
            Receive(Recoverable);
            await WaitAsync();
            _runManager.Leave();
            await EnterAsync(Ready(1000));
            _nowMs += 100;
            Assert.That(_time.Current.ActiveMs, Is.EqualTo(100));
        });
    }

    [UnityTest]
    public IEnumerator 회생_안내는_입력을_막는_연출이_끝난_뒤에_알린다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Ready(1000));
            Assert.That(_flow.Recovery.IsReady, Is.True);
            Assert.That(new GetRecoveryUseCase(_flow).Execute(), Is.Null);

            IDisposable effect = _status.LockInput();
            Receive(Recoverable);
            await WaitAsync();
            Assert.That(_flow.Recovery.IsReady, Is.True);

            effect.Dispose();
            await WaitAsync();
            RecoveryDto recovery = new GetRecoveryUseCase(_flow).Execute();
            Assert.That(recovery.Shortage, Is.EqualTo(10));
            Assert.That(recovery.IsChance, Is.True);
            Assert.That(recovery.FirstAction.Type, Is.EqualTo(RecoveryActionDto.RefreshShop));
            Assert.That(recovery.FirstAction.EtherCost, Is.EqualTo(1));
            Assert.That(_left, Is.Zero);
        });
    }

    [UnityTest]
    public IEnumerator 모든_방법이_사라지면_연출_뒤에_한_번_나가고_지난_회차의_판정은_버린다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Ready(1000));
            using (_status.LockInput())
            {
                Receive(Exhausted);
                await WaitAsync();
                Assert.That(_left, Is.Zero);
            }

            await WaitAsync();
            Assert.That(_left, Is.EqualTo(1));
            Assert.That(_flow.Recovery, Is.Null);

            // 연출 중에 먼저 나간 회차의 판정은 다음 회차를 끝내지 않는다.
            await EnterAsync(Ready(1000));
            IDisposable effect = _status.LockInput();
            Receive(Exhausted);
            _runManager.Leave();
            effect.Dispose();
            await EnterAsync(Ready(1000));
            Assert.That(_left, Is.EqualTo(2));
            Assert.That(_runManager.IsPlaying, Is.True);
        });
    }

    [UnityTest]
    public IEnumerator 게임_오버는_연출이_끝난_뒤에_한_번만_나간다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            var levels = new List<int>();
            var effect = new UniTaskCompletionSource();
            new PlayGameOverUseCase(_flow, _runState).Requested += level =>
            {
                levels.Add(level);
                return effect.Task;
            };
            await EnterAsync(Ready(1000));
            Receive(Exhausted);
            _runState.Apply(JsonSerializer.Deserialize<JsonElement>(@"{""run"":{""highest_level"":23,""forge_stage"":3}}"));
            await WaitAsync();
            Assert.That(levels, Is.EqualTo(new[] { 23 }));
            Assert.That(_left, Is.Zero);

            effect.TrySetResult();
            await WaitAsync();
            Assert.That(_left, Is.EqualTo(1));

            // 연출 중에 통신이 끊겨 먼저 나왔으면 다시 나가지 않는다.
            effect = new UniTaskCompletionSource();
            await EnterAsync(Ready(1000));
            Receive(Exhausted);
            await WaitAsync();
            _runManager.Leave();
            await EnterAsync(Ready(1000));
            effect.TrySetResult();
            await WaitAsync();
            Assert.That(_left, Is.EqualTo(2));
            Assert.That(_runManager.IsPlaying, Is.True);
        });
    }

    [UnityTest]
    public IEnumerator 마지막_기회는_결과가_달라질_수_있을_때만_서버에_묻는다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            var check = new CheckLastChanceUseCase(_flow);
            _repository.IsLastChance = true;

            await EnterAsync(Ready(100));
            Assert.That(await check.ForPurchaseAsync(1, "R19", null), Is.False);
            Receive(Ready(99));
            await WaitAsync();
            Assert.That(await check.ForRefreshAsync(), Is.False);
            Assert.That(_repository.Checked, Is.Empty);

            Assert.That(await check.ForPurchaseAsync(1, "R19", 2), Is.True);
            Receive(Recoverable);
            await WaitAsync();
            Assert.That(await check.ForRefreshAsync(), Is.True);
            Assert.That(_repository.Checked.Count, Is.EqualTo(2));
            Assert.That(
                JsonSerializer.Serialize(_repository.Checked[0]),
                Does.Contain(@"""type"":""purchase_relic""").And.Contain(@"""slot_index"":1")
                    .And.Contain(@"""relic_id"":""R19""").And.Contain(@"""replace_relic_slot"":2"));

            // 다른 행동 중에는 요청을 겹쳐 보내지 않는다.
            using (_status.LockInput())
            {
                Assert.That(await check.ForRefreshAsync(), Is.Null);
            }

            Assert.That(_repository.Checked.Count, Is.EqualTo(2));

            // 거절되면 안전하다고 보지 않는다.
            _repository.IsCheckFailed = true;
            Assert.That(await check.ForRefreshAsync(), Is.Null);
        });
    }

    [UnityTest]
    public IEnumerator 회생_검사가_늦어져도_응답_전에_안전하다고_반환하지_않는다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Recoverable);
            var check = new CheckLastChanceUseCase(_flow);
            var reply = new UniTaskCompletionSource<RpcResponseDto<RecoveryCheckDto>>();
            _repository.PendingCheck = reply;

            // FLW-61. 강제로 기다린 구간과 응답 이후의 클라이언트 처리 시간을 구분한다.
            var pending = check.ForRefreshAsync();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            await WaitAsync();
            clock.Stop();
            Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
            Assert.AreEqual(1, _repository.Checked.Count);
            var response = new RpcResponseDto<RecoveryCheckDto>
            {
                Success = true,
                Result = new RecoveryCheckDto { IsLastChance = true }
            };
            var wait = clock.Elapsed;
            clock.Restart();
            reply.TrySetResult(response);
            bool? warning = await pending;
            clock.Stop();
            Assert.AreEqual(true, warning);
            Assert.AreEqual(1, _repository.Checked.Count);
            UnityEngine.Debug.Log($"FLW-61 회생 모의 대기 {wait.TotalMilliseconds:F3}ms, " +
                $"응답 전달 후 완료까지 {clock.Elapsed.TotalMilliseconds:F3}ms");
        });
    }

    [UnityTest]
    public IEnumerator 새_판정을_받으면_이전_회생_안내로_행동하지_않는다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Ready(1000));
            var check = new CheckLastChanceUseCase(_flow);
            Receive(Recoverable);
            Assert.IsNull(await check.ForRefreshAsync());
            await WaitAsync();
            Receive(Ready(1000));
            _repository.CanAbandon = true;
            Assert.IsFalse(await _flow.AbandonAsync(new PlayTimeDto()));
            Assert.IsNull(_repository.Abandoned);
            await WaitAsync();
            Assert.That(await check.ForRefreshAsync(), Is.False);
            Assert.IsTrue(_runManager.IsPlaying);
        });
    }

    [UnityTest]
    public IEnumerator 같은_회차를_다시_열면_이전_검사와_포기_응답을_버린다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            await EnterAsync(Recoverable);
            var check = new CheckLastChanceUseCase(_flow);
            var reply = new UniTaskCompletionSource<RpcResponseDto<RecoveryCheckDto>>();
            _repository.PendingCheck = reply;
            var warning = check.ForRefreshAsync();
            _runManager.Leave();
            await EnterAsync(Recoverable);
            reply.TrySetResult(new RpcResponseDto<RecoveryCheckDto>
            {
                Success = true,
                Result = new RecoveryCheckDto { IsLastChance = false }
            });
            Assert.IsNull(await warning);

            var finish = new UniTaskCompletionSource<RpcResponseDto<RunEntryDto>>();
            _repository.PendingAbandon = finish;
            var abandon = _flow.AbandonAsync(new PlayTimeDto());
            _runManager.Leave();
            await EnterAsync(Recoverable);
            finish.TrySetResult(new RpcResponseDto<RunEntryDto> { Success = true });
            Assert.IsFalse(await abandon);
            Assert.IsTrue(_runManager.IsPlaying);
            Assert.AreEqual(2, _left);
        });
    }

    [UnityTest]
    public IEnumerator 포기는_회생_안내에서만_보내고_저장된_뒤에_나간다()
    {
        return UniTask.ToCoroutine(async () =>
        {
            var time = new PlayTimeDto { ElapsedMs = 7000 };
            await EnterAsync(Ready(1000));
            Assert.That(await _flow.AbandonAsync(time), Is.False);
            Assert.That(_repository.Abandoned, Is.Null);

            Receive(Recoverable);
            await WaitAsync();
            _repository.CanAbandon = false;
            Assert.That(await _flow.AbandonAsync(time), Is.False);
            Assert.That(_left, Is.Zero);

            _repository.CanAbandon = true;
            Assert.That(await _flow.AbandonAsync(time), Is.True);
            Assert.That(_repository.Abandoned, Is.SameAs(time));
            Assert.That(_left, Is.EqualTo(1));
        });
    }

    private static string Ready(long gold)
    {
        return $@"{{""status"":""ready"",""gold"":{gold},""cost"":10,""shortage"":0,""is_chance"":false,""first_action"":null}}";
    }

    private async UniTask EnterAsync(string flow)
    {
        _runs.Flow = flow;
        await _runManager.ResumeAsync();
        await WaitAsync();
    }

    private void Receive(string flow)
    {
        _runState.Restore(FakeRunRepository.CreateState(flow));
    }

    // 다음 갱신을 기다리는 처리와 입력 잠금을 기다리는 처리가 모두 지나가게 한다.
    private static UniTask WaitAsync()
    {
        return UniTask.DelayFrame(4);
    }

    private class FakeFlowRepository : GameFlowRepository
    {
        public FakeFlowRepository() : base(null)
        {
        }

        public bool IsLastChance { get; set; }
        public bool IsCheckFailed { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<RecoveryCheckDto>> PendingCheck { get; set; }
        public bool CanAbandon { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<RunEntryDto>> PendingAbandon { get; set; }
        public List<RecoveryActionDto> Checked { get; } = new();
        public PlayTimeDto Abandoned { get; private set; }

        public override UniTask<RpcResponseDto<RecoveryCheckDto>> CheckRecoveryAsync(RecoveryActionDto action)
        {
            Checked.Add(action);
            if (PendingCheck != null)
            {
                var pending = PendingCheck;
                PendingCheck = null;
                return pending.Task;
            }
            return UniTask.FromResult(new RpcResponseDto<RecoveryCheckDto>
            {
                Success = !IsCheckFailed,
                Result = IsCheckFailed ? null : new RecoveryCheckDto { IsLastChance = IsLastChance }
            });
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> AbandonAsync(PlayTimeDto playTime)
        {
            Abandoned = playTime;
            if (PendingAbandon != null)
            {
                return PendingAbandon.Task;
            }
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto> { Success = CanAbandon });
        }
    }

    private class FakeRunRepository : RunRepository
    {
        public FakeRunRepository() : base(null)
        {
        }

        public string BalanceVersionId { get; set; }
        public string Flow { get; set; }

        public static JsonElement CreateState(string flow)
        {
            using JsonDocument document = JsonDocument.Parse($@"{{""storage"":[null,null,null,null,null],
                ""active_equipment"":{{""instance_id"":""{Guid.NewGuid()}"",""current_level"":3}},
                ""buffs"":[],""run"":{{""forge_stage"":3}},""flow"":{flow}}}");
            return document.RootElement.Clone();
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = 5,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto { RunId = "run", Status = "in_progress", BalanceVersionId = BalanceVersionId }
                },
                StateChanges = CreateState(Flow)
            });
        }
    }
}
