using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;
using Phase = EndingSequence.Phase;

// 저장소는 같은 회차 스냅샷을 공유한다. 판정과 지급은 미리 정한 응답으로 대체한다.
public sealed class FullRunTests
{
    private Save _save;
    private RunManager _runs;
    private RunEndManager _end;
    private RunResultManager _results;
    private RunResultChoiceManager _choices;
    private GameFlowManager _flow;
    private RequestStatusManager _status;
    private BuffManager _buffs;
    private EquipmentManager _equipment;
    private StorageManager _storage;
    private RunStateManager _state;
    private RelicManager _relics;
    private CurrencyManager _currency;
    private ShopManager _shop;
    private SellManager _sell;
    private EnhanceManager _enhance;
    private int _over;
    private int _left;

    [SetUp]
    public void SetUp() => Initialize(new Save());

    private void Initialize(Save save)
    {
        _save = save;
        _over = _left = 0;
        var master = Master();
        _status = new RequestStatusManager();
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        _equipment = new EquipmentManager(master);
        _currency = new CurrencyManager(master);
        _relics = new RelicManager(master, null, _status);
        var synergy = new SynergyManager(master, _relics);
        _shop = new ShopManager(new Store(_save), master, _status, _currency, _relics, synergy, _buffs);
        _state = new RunStateManager(_currency, _equipment, _relics, synergy, _buffs, _shop);
        _sell = new SellManager(null, master, _status, _currency, _equipment, _relics, _buffs, _shop, _state);
        _storage = new StorageManager(new Exchange(_save), master, _equipment, _buffs, _sell, _shop,
            _currency, _relics, synergy, _status);
        var version = new RunVersion();
        var requests = new GameRequestManager(null, null, null, version);
        _enhance = new EnhanceManager(new Forge(_save), master, requests, _status, _currency,
            _equipment, _buffs, _sell, _state, () => _save.Clock);
        _runs = new RunManager(new Runs(_save), version, master, requests, _status, _buffs, _enhance, _state);
        _results = new RunResultManager();
        _end = new RunEndManager(requests, _runs, _results);
        var repository = new Flow(_save);
        _choices = new RunResultChoiceManager(_results, _runs, version, repository, entry => entry.RunResult);
        _flow = new GameFlowManager(repository, requests, _runs, _state, _status);
        _flow.Abandoned += _choices.ReceiveEnd;
        _flow.PlayGameOver = () =>
        {
            _over++;
            return UniTask.CompletedTask;
        };
        _runs.Left += () => _left++;
    }

    [UnityTest]
    public IEnumerator ClearAfterTradeResumeAndRetry() => UniTask.ToCoroutine(async () =>
    {
        Assert.IsNull((await _runs.CheckAsync()).Run);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        string id = _runs.Run.RunId;
        Guid first = _equipment.Active.InstanceId;
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
        await SellAsync();
        Assert.AreNotEqual(first, _equipment.Active.InstanceId);
        Assert.AreEqual(3, _currency.Balance.Ether);
        Assert.IsTrue(_shop.SetOpen(true));
        var offer = _shop.Snapshot;
        var purchase = await _shop.PurchaseAsync(offer.ShopVersion, offer.Slots[0], null, _ => UniTask.CompletedTask);
        Assert.AreEqual("R01", purchase.Result.RelicId);
        Assert.IsTrue(_shop.SetOpen(false));
        AssertPurchase();
        Guid sword = _equipment.Active.InstanceId;
        Guid spare = Guid.Empty;
        for (int level = 1; level <= 99; level++)
        {
            await HitAsync();
            Assert.AreEqual(level, _equipment.Active.CurrentLevel);
            if (level == 5)
            {
                spare = await StoreAndSwapAsync(id, sword);
            }
            if (level == 50)
            {
                _runs.Leave();
                Assert.IsTrue(_status.IsInputLocked);
                Assert.IsTrue(_buffs.IsTimerPaused);
                await _runs.ResumeAsync();
                await WaitForReadyAsync();
                Assert.AreEqual(id, _runs.Run.RunId);
                Assert.AreEqual(sword, _equipment.Active.InstanceId);
                Assert.AreEqual(50, _equipment.Active.CurrentLevel);
                AssertSpare(spare);
                AssertPurchase();
                AssertReady();
            }
        }
        Assert.AreEqual(2, _left);
        Assert.AreEqual(EnhanceState.TargetReached, _enhance.State);
        // 최종 요청을 보내기 전에 종료한다. 새 관리자는 저장된 장비와 구매 내역만 받는다.
        await RestartAsync(id, true);
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(99, _equipment.Active.CurrentLevel);
        Assert.AreEqual(7, _state.ForgeStage);
        Assert.IsFalse(_buffs.IsTimerPaused);
        AssertSpare(spare);
        AssertPurchase();
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.Zero(_enhance.Cost);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        var ending = await ClearAsync(id);
        var playback = ending.Playback();
        Assert.IsTrue(playback.Full);
        var sequence = new EndingSequence(Phase.Birth, playback.Full);
        sequence.Tick(7);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Detail, sequence.Current);
        sequence.ReadInput(false, false);
        sequence.ReadInput(true, true);
        Assert.AreEqual(Phase.Codex, sequence.Current);
        Assert.IsEmpty(_save.Phases);
        Assert.IsTrue(sequence.CompleteCodex());
        Assert.AreEqual(Phase.Story, sequence.Current);
        await ending.AdvanceAsync(id, "ending");
        sequence.Tick(8);
        ending = await RestartAsync(id);
        Assert.AreEqual("ending", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        sequence = new EndingSequence(Phase.Story, false);
        sequence.Tick(20);
        Assert.AreEqual(Phase.Credits, sequence.Current);
        await ending.AdvanceAsync(id, "credits");
        sequence.Tick(5);
        ending = await RestartAsync(id);
        Assert.AreEqual("credits", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        sequence = new EndingSequence(Phase.Credits, false);
        sequence.Tick(sequence.CreditSeconds);
        Assert.AreEqual(Phase.Done, sequence.Current);
        await ending.AdvanceAsync(id, "result");
        ending = await RestartAsync(id);
        Assert.IsNull(ending.Playback());
        Assert.IsTrue(_results.Current.CompletedCodex);
        CollectionAssert.AreEqual(new[] { "ending", "credits", "result" }, _save.Phases);
        await RetryAsync(id, "cleared");
    });

    [UnityTest]
    public IEnumerator QuitBeforeStoryReturnsToTitleAfterClear() => UniTask.ToCoroutine(async () =>
    {
        _save.Start();
        _save.Level = _save.Highest = 99;
        string id = _save.Id;
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        await ClearAsync(id);
        var ending = await RestartAsync(id);
        Assert.IsNull(ending.Playback());
        Assert.IsNull(_results.Current);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        Assert.IsEmpty(_save.Phases);
        await _runs.StartAsync();
        await WaitForReadyAsync();
        Assert.AreNotEqual(id, _runs.Run.RunId);
        AssertReady();
    });

    private async UniTask<EndingProgressManager> ClearAsync(string id)
    {
        Guid attempt = Guid.NewGuid();
        var final = await _enhance.EnhanceFinalAsync(attempt, null, Ignore, Ignore);
        Assert.AreEqual(attempt, final.Result.AttemptId);
        Assert.AreEqual(EnhanceState.Cleared, _enhance.State);
        _end.Keep(id, final.RunResult);
        Assert.IsNull(_results.Current);
        _runs.Leave();
        Assert.AreEqual(1, _left);
        Assert.Zero(_over);
        var ending = new EndingProgressManager(_results, new Progress(_save));
        Assert.AreEqual("birth", ending.Playback().Phase);
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        return ending;
    }

    private async UniTask<EndingProgressManager> RestartAsync(string id, bool inProgress = false)
    {
        Initialize(_save);
        var entry = await _runs.CheckAsync();
        Assert.AreEqual(id, entry.Run.RunId);
        Assert.AreEqual(inProgress, entry.HasRunInProgress);
        Assert.IsFalse(_runs.IsPlaying);
        _choices.RestoreCheck(entry);
        return new EndingProgressManager(_results, new Progress(_save));
    }

    private async UniTask<Guid> StoreAndSwapAsync(string id, Guid sword)
    {
        Assert.IsTrue((await _storage.StoreAsync(2, _ => UniTask.CompletedTask)).Success);
        Guid spare = _equipment.Active.InstanceId;
        Assert.AreNotEqual(sword, spare);
        Assert.AreEqual(0, _equipment.Active.CurrentLevel);
        _runs.Leave();
        await _runs.ResumeAsync();
        await WaitForReadyAsync();
        Assert.AreEqual(id, _runs.Run.RunId);
        Assert.AreEqual(spare, _equipment.Active.InstanceId);
        Assert.AreEqual(sword, _storage.Slots[2].InstanceId);
        Assert.AreEqual(5, _state.HighestLevel);
        Assert.AreEqual(2, _state.ForgeStage);
        AssertPurchase();
        // 새 검은 최초 지급 단계를 넘어야 교체할 수 있다.
        await HitAsync();
        var swap = await _storage.SwapAsync(2, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask);
        Assert.IsTrue(swap.Success);
        Assert.AreEqual(sword, _equipment.Active.InstanceId);
        Assert.AreEqual(5, _equipment.Active.CurrentLevel);
        AssertSpare(spare);
        AssertPurchase();
        AssertReady();
        return spare;
    }

    private void AssertSpare(Guid spare)
    {
        Assert.AreEqual(4, _storage.Slots.EmptyCount);
        Assert.AreEqual(spare, _storage.Slots[2].InstanceId);
        Assert.AreEqual(1, _storage.Slots[2].CurrentLevel);
    }

    private void AssertPurchase()
    {
        Assert.IsTrue(_shop.Snapshot.Slots[0].IsPurchased);
        Assert.AreEqual(2, _currency.Balance.Ether);
        CollectionAssert.AreEqual(new[] { "R01" }, _relics.GetEquippedIds());
    }

    [UnityTest]
    public IEnumerator ExhaustionEndsOnce() => EndRun(false);

    [UnityTest]
    public IEnumerator AbandonSkipsGameOver() => EndRun(true);

    [UnityTest]
    public IEnumerator InterruptedGameOverRestoresOnlyResult() => EndRun(false, true);

    private IEnumerator EndRun(bool abandon, bool interrupt = false) => UniTask.ToCoroutine(async () =>
    {
        await _runs.StartAsync();
        await WaitForReadyAsync();
        string id = _runs.Run.RunId;
        await HitAsync();
        _runs.Leave();
        _save.Recovery = abandon ? "recoverable" : "exhausted";
        var animation = new UniTaskCompletionSource();
        if (interrupt)
        {
            _flow.PlayGameOver = () =>
            {
                _over++;
                return animation.Task;
            };
        }
        await _runs.ResumeAsync();
        using (_status.LockInput())
        {
            if (!abandon)
            {
                _end.Keep(id, _save.Report("game_over", "result"));
            }
            await UniTask.DelayFrame(3);
            Assert.Zero(_over);
            Assert.IsTrue(_runs.IsPlaying);
        }
        await UniTask.DelayFrame(4);
        if (abandon)
        {
            Assert.IsTrue(await _flow.AbandonAsync(new PlayTimeDto()));
            Assert.IsFalse(await _flow.AbandonAsync(new PlayTimeDto()));
        }
        Assert.AreEqual(abandon ? 0 : 1, _over);
        if (interrupt)
        {
            Assert.IsTrue(_runs.IsPlaying);
            Assert.IsNull(_results.Current);
            _runs.Leave();
        }
        Assert.AreEqual(2, _left);
        Assert.IsTrue(_results.Current.CanChoose);
        if (interrupt)
        {
            // 같은 실행의 타이틀에서 다시 조회한다. 이전 연출의 완료는 새 회차에도 도착할 수 있다.
            _choices.RestoreCheck(await _runs.CheckAsync());
        }
        if (abandon)
        {
            var ending = await RestartAsync(id);
            Assert.IsNull(ending.Playback());
            Assert.Zero(_over);
        }
        await RetryAsync(id, abandon ? "abandoned" : "game_over");
        if (interrupt)
        {
            animation.TrySetResult();
            await UniTask.DelayFrame(1);
            Assert.AreEqual(1, _over);
            Assert.AreEqual(2, _left);
            Assert.IsNull(_results.Current);
            AssertReady();
        }
    });

    private async UniTask RetryAsync(string id, string reason)
    {
        Assert.IsFalse(_runs.IsPlaying);
        Assert.AreEqual(reason, _results.Current.Report.Status);
        Assert.IsTrue(_results.Current.CanChoose);
        Assert.IsTrue(await _choices.ChooseAsync(id, true));
        Assert.IsFalse(await _choices.ChooseAsync(id, true));
        await WaitForReadyAsync();
        Assert.AreEqual(2, _save.Starts);
        Assert.AreNotEqual(id, _runs.Run.RunId);
        Assert.IsNull(_results.Current);
        Assert.AreEqual(0, _equipment.Active.CurrentLevel);
        Assert.IsFalse(_shop.Snapshot.Slots[0].IsPurchased);
        Assert.IsEmpty(_relics.GetEquippedIds());
        Assert.AreEqual(5, _storage.Slots.EmptyCount);
        Assert.Zero(_currency.Balance.Ether);
        Assert.AreEqual(1, _state.ForgeStage);
        AssertReady();
        await HitAsync();
        Assert.AreEqual(1, _equipment.Active.CurrentLevel);
    }

    private async UniTask WaitForReadyAsync()
    {
        // 회차를 떠나기 전에 복원 직후의 회생 판정까지 소비한다. 이전 관리자의 입력 대기를 남기지 않는다.
        await UniTask.DelayFrame(4);
        Assert.IsTrue(_flow.Recovery.IsReady);
    }

    private void AssertReady()
    {
        Assert.IsTrue(_runs.IsPlaying);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
    }

    private static UniTask Ignore(EnhancePresentationPlan plan) => UniTask.CompletedTask;

    private async UniTask HitAsync()
    {
        AssertReady();
        Assert.IsTrue((await _enhance.EnhanceAsync(null, Ignore, Ignore)).Success);
    }

    private async UniTask SellAsync()
    {
        // SellRepository가 비가상이라 공개 메서드가 호출하는 같은 처리기에 전송 함수만 주입한다.
        var method = typeof(SellManager).GetMethod("RunAsync", BindingFlags.NonPublic | BindingFlags.Instance);
        Func<UniTask<RpcResponseDto<SellResponseDto>>> send = _save.SellAsync;
        Func<SalePreview, UniTask<bool>> confirm = _ => UniTask.FromResult(true);
        Func<SaleSummary, UniTask> play = _ => UniTask.CompletedTask;
        object[] args = { new[] { _equipment.Active }, send, confirm, play };
        var response = await (UniTask<RpcResponseDto<SellResponseDto>>)method.Invoke(_sell, args);
        Assert.AreEqual(response.Result.NewEquipmentId, _equipment.Active.InstanceId);
    }

    private static MasterDataManager Master()
    {
        var master = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentGradeDto.ContentId, EquipmentDefinitionDto.ContentId };
        var rows = keys.SelectMany(key => master.Rules.GetAll(EquipmentConfigDto.SystemType, key)).ToList();
        void Add<T>(string system, string key, T value, int level = 0)
        {
            rows.Add(new BalanceRuleDto
            {
                SystemType = system,
                ContentId = key,
                RuleLevel = level,
                RuleData = JsonSerializer.SerializeToElement(value)
            });
        }
        Add("shop", "shop_config", new ShopConfigDto { SlotCount = 3 });
        Add("equipment", "storage_config", new StorageConfigDto { SlotCount = 5 });
        Add("relic", "relic_config", new RelicConfigDto { SlotCount = 5 });
        Add("relic", "relic_effects", new RelicEffectDto());
        Add(SellConfigDto.SystemType, SellConfigDto.ContentId, new SellConfigDto
        {
            ConfirmLevel = 15,
            SpecialConfirmLevel = 50,
            MaxSellLevel = 99,
            MaxSaleMultiplier = 2
        });
        Add(SellConfigDto.SystemType, SellPriceDto.ContentId, new SellPriceDto { Level = 1, BaseSellPrice = 10 }, 1);
        Add(EnhanceConfigDto.SystemType, EnhanceConfigDto.ContentId, new EnhanceConfigDto { InputCooldown = 0.2f });
        Add(EnhanceConfigDto.SystemType, EnhanceComboTierDto.ContentId, new EnhanceComboTierDto());
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, new BalanceRuleSet("test", rows));
        return master;
    }

    private sealed class Save
    {
        public readonly List<string> Phases = new();
        public int Starts;
        public Guid Sword;
        public int Level;
        public int Highest;
        public EquipmentInstanceDto[] Storage;
        public int Ether;
        public bool Bought;
        public double Clock;
        public string Recovery;
        public RunResultDto Result;
        public string Id => $"run-{Starts}";

        public void Start()
        {
            Starts++;
            Sword = Guid.NewGuid();
            Level = Ether = 0;
            Highest = 0;
            Storage = new EquipmentInstanceDto[5];
            Bought = false;
            Recovery = "ready";
            Result = null;
        }

        public RunResultDto Report(string status, string phase)
        {
            Result = JsonSerializer.Deserialize<RunResultDto>(@"{""statistics"":{},""initial_growth"":{},
                ""final_state"":{""statistics"":{},""codex_growth"":{""target"":55,""registered"":10}}}");
            Result.RunId = Id;
            Result.Status = status;
            if (status == "cleared")
            {
                Result.FinalState.CodexGrowth.Registered = 55;
                Result.FinalState.CodexGrowth.IsComplete = true;
            }
            Result.EndingPhase = phase;
            return Result;
        }

        public UniTask<RpcResponseDto<T>> Reply<T>(T result)
        {
            var shop = new ShopStateDto
            {
                ShopVersion = Bought ? 2 : 1,
                Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto
                {
                    SlotIndex = i,
                    RelicId = $"R0{i + 1}",
                    IsPurchased = Bought && i == 0
                }).ToArray()
            };
            var state = new
            {
                storage = Storage,
                relics = Bought ? new[] { new UserRelicDto { RelicId = "R01", PurchasePrice = 1 } } : Array.Empty<UserRelicDto>(),
                synergy_records = Array.Empty<object>(),
                synergy = new { pending = Array.Empty<object>() },
                active_equipment = new { instance_id = Sword, current_level = Level },
                buffs = Array.Empty<object>(),
                run = new { highest_level = Highest, forge_stage = 1 + new[] { 5, 15, 30, 50, 75, 99, 100 }.Count(x => Highest >= x) },
                flow = new { status = Recovery },
                enhance = new
                {
                    combo = 0,
                    target_level = 99,
                    paused_equipment_id = Level == 99 ? Sword : (Guid?)null,
                    preview = new { cost = Level == 99 ? 0 : 10, is_affordable = true, is_free = Level == 99, probabilities = new { }, steps = Array.Empty<object>() }
                },
                currency = new CurrencySnapshotDto
                {
                    Gold = 10000,
                    Ether = Ether,
                    RunStats = new CurrencyRunStatsDto(),
                    LifetimeStats = new CurrencyLifetimeStatsDto()
                },
                shop
            };
            return UniTask.FromResult(new RpcResponseDto<T>
            {
                Success = true,
                SaveVersion = 1,
                Result = result,
                StateChanges = JsonSerializer.SerializeToElement(state),
                RunResult = Result
            });
        }

        public UniTask<RpcResponseDto<SellResponseDto>> SellAsync()
        {
            Sword = Guid.NewGuid();
            Level = 0;
            Ether = 3;
            return Reply(new SellResponseDto { TotalEther = 3, NewEquipmentId = Sword });
        }
    }

    private sealed class Runs : RunRepository
    {
        private readonly Save _save;
        public Runs(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<RunEntryDto>> StartAsync(string executionId, RunVersion replaced)
        {
            _save.Start();
            return Entry();
        }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId) =>
            _save.Starts == 0 ? _save.Reply(new RunEntryDto()) : Entry();

        private UniTask<RpcResponseDto<RunEntryDto>> Entry() => _save.Reply(new RunEntryDto
        {
            Run = new RunSummaryDto
            {
                RunId = _save.Id,
                Status = _save.Result?.Status ?? "in_progress",
                BalanceVersionId = "test"
            },
            // load_game은 본편 시작 전 종료한 회차의 결과를 다시 열지 않는다.
            RunResult = _save.Result?.EndingPhase == "birth" ? null : _save.Result
        });
    }

    private sealed class Forge : EnhanceRepository
    {
        private readonly Save _save;
        public Forge(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto timer, PlayTimeDto time) => Hit(equipmentId, null);

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
            Guid equipmentId, Guid attemptId, BuffTimerSampleDto timer, PlayTimeDto time) => Hit(equipmentId, attemptId);

        private UniTask<RpcResponseDto<EnhanceResultDto>> Hit(Guid equipmentId, Guid? attempt)
        {
            Assert.AreEqual(_save.Sword, equipmentId);
            Assert.AreEqual(_save.Level == 99, attempt.HasValue);
            _save.Clock += 250;
            _save.Level++;
            _save.Highest = Math.Max(_save.Highest, _save.Level);
            if (attempt.HasValue)
            {
                _save.Report("cleared", "birth");
            }
            return _save.Reply(new EnhanceResultDto
            {
                EquipmentId = equipmentId,
                AttemptId = attempt,
                IsFinal = attempt.HasValue,
                IsCleared = attempt.HasValue,
                LevelBefore = _save.Level - 1,
                LevelAfter = _save.Level,
                InitialResult = "success",
                FinalResult = "success",
                Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
                Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
            });
        }
    }

    private sealed class Exchange : StorageRepository
    {
        private readonly Save _save;
        public Exchange(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<StorageResponseDto>> StoreAsync(Guid active, int slot, Guid? sell)
        {
            Assert.AreEqual(_save.Sword, active);
            Assert.IsNull(sell);
            Assert.IsNull(_save.Storage[slot]);
            return Replace(slot, new EquipmentInstanceDto { InstanceId = Guid.NewGuid() }, "store");
        }

        public override UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
        {
            Assert.AreEqual(_save.Storage[slot].InstanceId, target);
            return Replace(slot, _save.Storage[slot], "swap");
        }

        private UniTask<RpcResponseDto<StorageResponseDto>> Replace(int slot, EquipmentInstanceDto next, string action)
        {
            var stored = new EquipmentInstanceDto
            {
                InstanceId = _save.Sword,
                CurrentLevel = _save.Level,
                SlotIndex = slot,
                StoredOrder = action == "store" ? 0 : 1
            };
            _save.Storage[slot] = stored;
            _save.Sword = next.InstanceId;
            _save.Level = next.CurrentLevel;
            return _save.Reply(new StorageResponseDto
            {
                Action = action,
                SlotIndex = slot,
                StoredEquipmentId = stored.InstanceId,
                NewEquipmentId = next.InstanceId,
                IsComboReset = true
            });
        }
    }

    private sealed class Store : ShopRepository
    {
        private readonly Save _save;
        public Store(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, int? replace)
        {
            Assert.AreEqual(1, version);
            Assert.AreEqual(3, _save.Ether);
            _save.Bought = true;
            _save.Ether = 2;
            return _save.Reply(new ShopResponseDto { RelicId = slot.RelicId, Price = 1, EtherDelta = -1 });
        }
    }

    private sealed class Flow : GameFlowRepository
    {
        private readonly Save _save;
        public Flow(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<RunEntryDto>> AbandonAsync(PlayTimeDto playTime) =>
            _save.Reply(new RunEntryDto { RunResult = _save.Report("abandoned", "result") });
    }

    private sealed class Progress : EndingProgressRepository
    {
        private readonly Save _save;
        public Progress(Save save) : base(null) => _save = save;

        public override UniTask<RpcResponseDto<EndingProgressDto>> SaveAsync(string runId, string phase)
        {
            Assert.AreEqual(_save.Id, runId);
            _save.Phases.Add(phase);
            return _save.Reply(new EndingProgressDto { Report = _save.Report("cleared", phase) });
        }
    }
}
