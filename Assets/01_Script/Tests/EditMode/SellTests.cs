using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;

public class SellTests
{
    private static readonly SellConfigDto Config = new()
    {
        SaleDuration = 0.2f,
        ConfirmLevel = 50,
        SpecialConfirmLevel = 99,
        MaxSellLevel = 99,
        MaxSaleMultiplier = 3,
        MaxBulkSaleCount = 5
    };

    private EquipmentManager _equipmentManager;
    private CurrencyManager _currency;
    private BuffManager _buffManager;
    private RelicManager _relicManager;
    private SellManager _sellManager;
    private RequestStatusManager _status;
    private BatchRepository _repository;

    [SetUp]
    public void SetUp()
    {
        MasterDataManager masterData = CreateMasterData();
        _status = new RequestStatusManager();
        _currency = new CurrencyManager(masterData);
        _equipmentManager = new EquipmentManager(masterData);
        _relicManager = new RelicManager(masterData, null, _status);
        var synergy = new SynergyManager(masterData, _relicManager);
        _buffManager = new BuffManager(_status, new BuffTimer(() => 0));
        var shop = new ShopManager(null, masterData, _status, _currency, _relicManager, synergy, _buffManager);
        _repository = new BatchRepository();
        _sellManager = new SellManager(
            _repository, masterData, _status, _currency, _equipmentManager, _relicManager, _buffManager, shop,
            new RunStateManager(_currency, _equipmentManager, _relicManager, synergy, _buffManager, shop));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void SellKeyAndButtonShareOneAttemptOnImmediateRejection(bool keyFirst)
    {
        _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto
        {
            ActiveEquipment = new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = 10 },
            Storage = new List<EquipmentInstanceDto>()
        });
        var root = new GameObject("SellInputTest", typeof(RectTransform));
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var view = root.AddComponent<SellInputView>();
            var type = typeof(SellInputView);
            var field = type.GetField("_button", Fields);
            var button = root.AddComponent(field.FieldType);
            field.SetValue(view, button);
            type.GetField("_confirmPopup", Fields).SetValue(view, root.AddComponent<SellConfirmPopup>());
            var click = (UnityEngine.Events.UnityEvent)field.FieldType.GetProperty("onClick").GetValue(button);
            var key = type.GetMethod("OnSellPerformed", Fields);
            var context = Activator.CreateInstance(key.GetParameters()[0].ParameterType);
            void Press() => key.Invoke(view, new[] { context });
            view.Initialize(new SellActiveEquipmentUseCase(_sellManager, _equipmentManager,
                new PlaySaleEffectUseCase(_sellManager, null, null)));
            root.SetActive(true);
            var interactable = field.FieldType.GetProperty("interactable");
            interactable.SetValue(button, false);
            Press();
            Assert.AreEqual(0, _repository.Calls);
            interactable.SetValue(button, true);
            if (keyFirst)
            {
                Press();
                click.Invoke();
            }
            else
            {
                click.Invoke();
                Press();
            }
            Assert.AreEqual(1, _repository.Calls);
            Assert.IsTrue(_sellManager.CanSell);
            Assert.IsFalse(_buffManager.IsTimerPaused);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void SalePressCannotCarryAcrossBlessingOrEquipmentSwap()
    {
        void Equip() => _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto
        {
            ActiveEquipment = new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = 10 },
            Storage = new List<EquipmentInstanceDto>()
        });
        var root = new GameObject("SellButton");
        try
        {
            Equip();
            var sale = new SellActiveEquipmentUseCase(_sellManager, _equipmentManager, null);
            var guard = root.AddComponent<SellButtonPressGuard>();
            guard.Initialize(() => sale.InputTarget);
            var data = new PointerEventData(null) { eligibleForClick = true };
            using (_status.LockInput())
            {
                guard.OnPointerDown(data);
            }
            guard.OnPointerUp(data);
            Assert.IsFalse(data.eligibleForClick);

            data.eligibleForClick = true;
            guard.OnPointerDown(data);
            Equip();
            guard.OnPointerUp(data);
            Assert.IsFalse(data.eligibleForClick);

            data.eligibleForClick = true;
            guard.OnPointerDown(data);
            guard.OnPointerUp(data);
            Assert.IsTrue(data.eligibleForClick);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(0, false, SaleConfirmLevel.None)]
    [TestCase(49, false, SaleConfirmLevel.None)]
    [TestCase(0, true, SaleConfirmLevel.Confirm)]
    [TestCase(50, false, SaleConfirmLevel.Confirm)]
    [TestCase(98, true, SaleConfirmLevel.Confirm)]
    [TestCase(99, true, SaleConfirmLevel.SpecialWarning)]
    [TestCase(100, false, SaleConfirmLevel.Blocked)]
    public void 단계와_사라질_효과로_확인_방식을_정한다(int level, bool hasLostEffect, SaleConfirmLevel expected)
    {
        Assert.That(SaleConfirmPolicy.Judge(Config, level, hasLostEffect), Is.EqualTo(expected));
    }

    [Test]
    public void 표시_가격은_세_배로_제한하고_반올림한다()
    {
        Assert.That(SalePriceCalculator.Calculate(525, 1.25m, 3), Is.EqualTo(656));
        Assert.That(SalePriceCalculator.Calculate(10, 1.25m, 3), Is.EqualTo(13));
        Assert.That(SalePriceCalculator.Calculate(100, 4.5m, 3), Is.EqualTo(300));
    }

    [Test]
    public void 추가_에테르는_기본_지급_대상에만_더한다()
    {
        Assert.That(EtherRewardCalculator.Calculate(0, 2), Is.Zero);
        Assert.That(EtherRewardCalculator.Calculate(1, 2), Is.EqualTo(3));
    }

    [Test]
    public void 일괄_판매는_다섯_개까지_고르고_99강은_고르지_않는다()
    {
        var selection = new BulkSaleSelection();
        EquipmentInstance[] items = Enumerable.Range(0, 6).Select(slot => Equipment(10, 0, slot)).ToArray();

        Assert.That(selection.Toggle(Equipment(99, 0, 0), Config), Is.False);
        Assert.That(items.Select(item => selection.Toggle(item, Config)),
            Is.EqualTo(new[] { true, true, true, true, true, false }));
        Assert.That(selection.Toggle(items[0], Config), Is.True);
        Assert.That(selection.Toggle(items[5], Config), Is.True);
        Assert.That(selection.Ids, Is.EqualTo(items.Skip(1).Select(item => item.InstanceId)));
    }

    [Test]
    public void 무상_교체는_전액_초과나_보관_판매와_구별한다()
    {
        var balance = new CurrencyBalance(new CurrencySnapshotDto());
        var receipt = new SoldItemDto { Kind = "normal", Gold = 230 };
        var response = new SellResponseDto
        {
            SaleType = "active",
            Sold = new[] { receipt },
            NewEquipmentId = Guid.NewGuid(),
            GoldOverflow = 230
        };
        Assert.IsFalse(new SaleSummary(response, balance).IsFreeReplacement);
        response.GoldOverflow = 0;
        receipt.Gold = 0;
        receipt.Kind = "zero_value";
        var free = new SaleSummary(response, balance);
        Assert.IsTrue(free.IsFreeReplacement);
        Assert.AreEqual((0L, 0), (free.Gold, free.Ether));
        response.SaleType = "stored";
        response.NewEquipmentId = null;
        Assert.IsFalse(new SaleSummary(response, balance).IsFreeReplacement);
    }

    [Test]
    public void 선택_순서와_무상_슬롯을_혼합_판매_영수증에_맞춘다()
    {
        var selection = new BulkSaleSelection();
        var free = Equipment(40, 40, 4);
        var paid = Equipment(15, 0, 0);
        var gold = Equipment(10, 0, 2);
        var storage = new[] { paid, null, gold, null, free };
        foreach (var item in new[] { free, gold, paid })
        {
            Assert.IsTrue(selection.Toggle(item, Config));
        }
        var items = selection.Resolve(storage, Config);
        CollectionAssert.AreEqual(new[] { free, gold, paid }, items);
        var response = new SellResponseDto
        {
            SaleType = "bulk",
            TotalGold = 755,
            TotalEther = 1,
            Sold = new[]
            {
                new SoldItemDto { EquipmentId = paid.InstanceId, Gold = 525, Ether = 1 },
                new SoldItemDto { EquipmentId = gold.InstanceId, Gold = 230 },
                new SoldItemDto { EquipmentId = free.InstanceId, Kind = "zero_value" }
            }
        };
        var selected = items.Select(item => (item.InstanceId, item.SlotIndex.Value)).ToArray();
        var balance = new CurrencyBalance(new CurrencySnapshotDto { Gold = 755, Ether = 999 });
        var summary = new SaleSummary(response, balance, selected);
        CollectionAssert.AreEqual(new[] { 4, 2, 0 }, summary.SoldSlots);
        Assert.AreEqual(1, summary.RewardIndex(0, false));
        Assert.AreEqual(2, summary.RewardIndex(1, false));
        Assert.AreEqual(1, summary.RewardIndex(2, false));
        Assert.AreEqual(2, summary.RewardIndex(0, true));
        response.TotalEther = 0;
        response.EtherOverflow = 1;
        Assert.AreEqual(-1, new SaleSummary(response, balance, selected).RewardIndex(0, true));
        storage[2] = null;
        Assert.IsEmpty(selection.Resolve(storage, Config));
    }

    [Test]
    public void 미리보기는_무상_장비를_빼고_유물_배율과_에테르를_더한다()
    {
        // R03(+25%)과 R13(+75%, 에테르 +2)
        _relicManager.Apply(new RelicChangesDto { Relics = new[] { Relic("R03", 0), Relic("R13", 1) } });

        SalePreview preview = _sellManager.Preview(
            new[] { Equipment(15, 0, 0), Equipment(14, 0, 1), Equipment(20, 20, 2) });

        Assert.That(preview.Gold, Is.EqualTo(1148 + 809));
        Assert.That(preview.Ether, Is.EqualTo(3));
        Assert.That(preview.ConfirmLevel, Is.EqualTo(SaleConfirmLevel.None));
    }

    [Test]
    public void 판매_대상에_묶인_효과만_안내한다()
    {
        EquipmentInstance stored = Equipment(40, 40, 0);
        EquipmentInstance other = Equipment(10, 0, 1);
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[
            {{""source_id"":""SB04"",""equipment_instance_id"":""{stored.InstanceId}"",""applicable"":false,""reason"":""STORED""}},
            {{""source_id"":""B04"",""equipment_instance_id"":""{Guid.NewGuid()}"",""applicable"":true}},
            {{""source_id"":""SB02"",""applicable"":true}}]}}"));

        SalePreview preview = _sellManager.Preview(new[] { stored });

        Assert.That(preview.LostEffectIds, Is.EqualTo(new[] { "SB04" }));
        Assert.That(preview.ConfirmLevel, Is.EqualTo(SaleConfirmLevel.Confirm));
        Assert.That(_sellManager.Preview(new[] { other }).LostEffectIds, Is.Empty);
        // 보관 장비의 효과는 버프 화면에 나오지 않는다.
        Assert.That(_buffManager.Buffs.Select(buff => buff.SourceId), Is.EqualTo(new[] { "SB02", "B04" }));
    }

    [Test]
    public void 무상_일괄_판매는_확인과_연출_중_재입력을_막고_외부_잠금은_보존한다()
    {
        var item = StoreFreeEquipment();
        var animation = new UniTaskCompletionSource();
        var pending = _sellManager.SellBatchAsync(new[] { item }, _ =>
        {
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsTrue(_buffManager.IsTimerPaused);
            return UniTask.FromResult(true);
        }, summary =>
        {
            Assert.AreEqual((0L, 0), (summary.Gold, summary.Ether));
            CollectionAssert.AreEqual(new[] { 2 }, summary.SoldSlots);
            return animation.Task;
        });
        Assert.AreEqual(SaleState.Animating, _sellManager.State);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffManager.IsTimerPaused);
        Assert.IsNull(_sellManager.SellBatchAsync(new[] { item }, null, null).GetAwaiter().GetResult());
        Assert.AreEqual(1, _repository.Calls);
        using (_status.LockInput())
        {
            animation.TrySetResult();
            Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsFalse(_buffManager.IsTimerPaused);
        }
        Assert.IsTrue(_sellManager.CanSell);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 계정_전환_뒤_이전_판매_확인과_응답을_버린다(bool duringConfirmation)
    {
        _buffManager.Presentation.BeginAccount();
        var choice = new UniTaskCompletionSource<bool>();
        _repository.Delay = new UniTaskCompletionSource<RpcResponseDto<SellResponseDto>>();
        int animations = 0;
        var pending = _sellManager.SellBatchAsync(new[] { StoreFreeEquipment() }, _ => choice.Task, _ =>
        {
            animations++;
            return UniTask.CompletedTask;
        });
        Assert.AreEqual(SaleState.AwaitingConfirmation, _sellManager.State);
        if (!duringConfirmation)
        {
            choice.TrySetResult(true);
            Assert.AreEqual(SaleState.Requesting, _sellManager.State);
        }
        _buffManager.Presentation.BeginAccount();
        if (duringConfirmation)
        {
            choice.TrySetResult(true);
        }
        _repository.Delay.TrySetResult(new RpcResponseDto<SellResponseDto> { Success = true });
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(duringConfirmation ? 0 : 1, _repository.Calls);
        Assert.AreEqual(0, animations);
        Assert.IsTrue(_sellManager.CanSell);
        Assert.IsFalse(_buffManager.IsTimerPaused);
        Assert.IsFalse(_status.IsInputLocked);
    }

    private EquipmentInstance StoreFreeEquipment()
    {
        var item = new EquipmentInstanceDto
        {
            InstanceId = Guid.NewGuid(),
            CurrentLevel = 50,
            InitialLevel = 50,
            SlotIndex = 2
        };
        _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto
        {
            Storage = new List<EquipmentInstanceDto> { null, null, item, null, null }
        });
        return _equipmentManager.Storage[2];
    }

    [TestCase(40, SaleConfirmLevel.Confirm)]
    [TestCase(50, SaleConfirmLevel.Confirm)]
    [TestCase(99, SaleConfirmLevel.SpecialWarning)]
    public void 판매_입력이_겹쳐도_소실_경고는_한번이고_취소_후_재시도한다(int level, SaleConfirmLevel warning)
    {
        var id = Guid.NewGuid();
        _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto
        {
            ActiveEquipment = new EquipmentInstanceDto
            {
                InstanceId = id,
                CurrentLevel = level,
                HighestLevel = level,
                InitialLevel = level == 40 ? 40 : 0
            },
            Storage = new List<EquipmentInstanceDto>()
        });
        string[] effects = level == 40 ? new[] { "B04", "B07", "SB04" } : new[] { "B04", "B07" };
        _buffManager.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            buffs = effects.Select(effect => new { source_id = effect, equipment_instance_id = id })
        }));
        var sale = new SellActiveEquipmentUseCase(_sellManager, _equipmentManager,
            new PlaySaleEffectUseCase(_sellManager, null, null));
        int prompts = 0;
        var choice = new UniTaskCompletionSource<bool>();
        UniTask<bool> Confirm(SalePreview preview)
        {
            prompts++;
            Assert.AreEqual(warning, preview.ConfirmLevel);
            CollectionAssert.AreEquivalent(effects, preview.LostEffectIds);
            Assert.AreEqual(level == 40 ? 0 : level == 50 ? 38405 : 6889757, preview.Gold);
            Assert.IsTrue(_status.IsInputLocked && _buffManager.IsTimerPaused);
            return choice.Task;
        }

        var pending = sale.ExecuteAsync(Confirm);
        Assert.IsNull(sale.ExecuteAsync(Confirm).GetAwaiter().GetResult());
        Assert.AreEqual(1, prompts);
        choice.TrySetResult(false);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(0, _repository.Calls);
        Assert.IsTrue(_sellManager.CanSell);
        Assert.IsFalse(_buffManager.IsTimerPaused);
        choice = new UniTaskCompletionSource<bool>();
        var retry = sale.ExecuteAsync(Confirm);
        choice.TrySetResult(true);
        Assert.IsFalse(retry.GetAwaiter().GetResult().Success);
        Assert.AreEqual(2, prompts);
        Assert.AreEqual(1, _repository.Calls);
        Assert.IsTrue(_sellManager.CanSell);
        Assert.IsFalse(_buffManager.IsTimerPaused);
    }

    [Test]
    public void 확인_중_소실_효과가_바뀌면_같은_등급과_금액이어도_다시_확인한다()
    {
        var item = StoreFreeEquipment();
        var choice = new UniTaskCompletionSource<bool>();
        var pending = _sellManager.SellAsync(item, _ => choice.Task, null);
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[
            {{""source_id"":""SB04"",""equipment_instance_id"":""{item.InstanceId}"",""reason"":""STORED""}}]}}"));
        choice.TrySetResult(true);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(0, _repository.Calls);
        Assert.IsTrue(_sellManager.CanSell);
        CollectionAssert.AreEqual(new[] { "SB04" }, _sellManager.Preview(new[] { item }).LostEffectIds);
    }

    [TestCase(99, 0)]
    [TestCase(15, 15)]
    [TestCase(14, 0)]
    [TestCase(15, 0)]
    public void 다섯_개_확인_중_대상이나_정산이_바뀌면_이전_동의로_판매하지_않는다(int level, int initial)
    {
        var snapshot = new EquipmentSnapshotDto
        {
            Storage = Enumerable.Range(0, 5).Select(slot => new EquipmentInstanceDto
            {
                InstanceId = Guid.NewGuid(),
                SlotIndex = slot,
                CurrentLevel = slot == 0 ? 50 : 15
            }).ToList()
        };
        _equipmentManager.ApplySnapshot(snapshot);
        var sale = new BulkSellUseCase(_sellManager, _equipmentManager, new PlaySaleEffectUseCase(_sellManager, null, null));
        foreach (var item in snapshot.Storage)
        {
            Assert.IsTrue(sale.Toggle(item.InstanceId));
        }
        var choice = new UniTaskCompletionSource<bool>();
        var pending = sale.ExecuteAsync(preview =>
        {
            Assert.AreEqual(40505, preview.Gold);
            Assert.AreEqual(12, preview.Ether);
            return choice.Task;
        });
        snapshot.Storage[4].CurrentLevel = level;
        snapshot.Storage[4].InitialLevel = initial;
        _equipmentManager.ApplySnapshot(snapshot);
        if (level == 15 && initial == 0)
        {
            _relicManager.Apply(new RelicChangesDto { Relics = new[] { Relic("R13", 0) } });
        }
        choice.TrySetResult(true);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(0, _repository.Calls);
        Assert.AreEqual(5, sale.SelectedIds.Count);
        Assert.IsTrue(_sellManager.CanSell);
        Assert.IsFalse(_buffManager.IsTimerPaused);
        if (level == 99)
        {
            Assert.IsNull(sale.GetPreview());
            return;
        }
        var updated = sale.GetPreview();
        if (level == 15 && initial == 0)
        {
            Assert.Greater(updated.Gold, 40505);
            Assert.AreEqual(22, updated.Ether);
            return;
        }
        Assert.AreEqual(initial == 15 ? 39980 : 40350, updated.Gold);
        Assert.AreEqual(11, updated.Ether);
    }

    [Test]
    public void StoredSaleKeepsSelectionOnCancelAndWaitsForAllEffects()
    {
        var storage = Enumerable.Range(0, 5).Select(slot => new EquipmentInstanceDto
        {
            InstanceId = Guid.NewGuid(),
            SlotIndex = slot,
            CurrentLevel = slot == 4 ? 99 : 15
        }).ToList();
        _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto { Storage = storage });
        _buffManager.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            buffs = new[] { new { source_id = "SB04", equipment_instance_id = storage[2].InstanceId, reason = "STORED" } }
        }));
        var notices = new ShowCurrencyChangesUseCase(_currency);
        var effects = new PlaySaleEffectUseCase(_sellManager, notices, null);
        var sale = new BulkSellUseCase(_sellManager, _equipmentManager, effects);
        Assert.IsFalse(sale.Toggle(storage[4].InstanceId));
        int[] order = { 2, 0, 3, 1 };
        foreach (int slot in order)
        {
            Assert.IsTrue(sale.Toggle(storage[slot].InstanceId));
        }
        var preview = sale.GetPreview();
        Assert.AreEqual(2100, preview.Gold);
        Assert.AreEqual(4, preview.Ether);
        StringAssert.Contains("계승 장비의 첫 대성공 보장", SaleMessage.GetLostEffects(preview.LostEffectIds));
        int prompts = 0;
        UniTask<bool> Confirm(SalePreview shown)
        {
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsTrue(_buffManager.IsTimerPaused);
            CollectionAssert.AreEqual(preview.LostEffectIds, shown.LostEffectIds);
            return UniTask.FromResult(++prompts == 2);
        }
        Assert.IsNull(sale.ExecuteAsync(Confirm).GetAwaiter().GetResult());
        Assert.AreEqual(0, _repository.Calls);
        CollectionAssert.AreEqual(order.Select(i => storage[i].InstanceId), sale.SelectedIds);
        Assert.IsFalse(_buffManager.IsTimerPaused);

        var animation = new UniTaskCompletionSource();
        effects.Requested += summary =>
        {
            CollectionAssert.AreEqual(order, summary.SoldSlots);
            Assert.AreEqual(0.2f, effects.Duration);
            return animation.Task;
        };
        _repository.Delay = new UniTaskCompletionSource<RpcResponseDto<SellResponseDto>>();
        var pending = sale.ExecuteAsync(Confirm);
        Assert.AreEqual(SaleState.Requesting, _sellManager.State);
        Assert.IsTrue(_buffManager.IsTimerPaused);
        _repository.Delay.TrySetResult(new RpcResponseDto<SellResponseDto>
        {
            Success = true,
            StateChanges = Parse(@"{""currency"":{""gold"":2100,""ether"":4,""run_stats"":{},""lifetime_stats"":{}}}"),
            Result = new SellResponseDto
            {
                SaleType = "bulk",
                TotalGold = 2100,
                TotalEther = 4,
                Sold = storage.Take(4).Select(item => new SoldItemDto
                { EquipmentId = item.InstanceId, Gold = 525, Ether = 1 }).ToArray()
            }
        });
        Assert.AreEqual(SaleState.Animating, _sellManager.State);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffManager.IsTimerPaused);
        Assert.IsNull(sale.ExecuteAsync(Confirm).GetAwaiter().GetResult());
        Assert.AreEqual(2, prompts);
        Assert.AreEqual(1, _repository.Calls);
        animation.TrySetResult();
        Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
        Assert.IsEmpty(sale.SelectedIds);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffManager.IsTimerPaused);
    }

    private sealed class BatchRepository : SellRepository
    {
        public BatchRepository() : base(null)
        {
        }

        public int Calls { get; private set; }
        public override UniTask<RpcResponseDto<SellResponseDto>> SellAsync(Guid equipmentId)
        {
            Calls++;
            return UniTask.FromResult(new RpcResponseDto<SellResponseDto> { Success = false });
        }
        public UniTaskCompletionSource<RpcResponseDto<SellResponseDto>> Delay { get; set; }

        public override UniTask<RpcResponseDto<SellResponseDto>> SellBatchAsync(IReadOnlyList<Guid> equipmentIds)
        {
            Calls++;
            if (Delay != null)
            {
                return Delay.Task;
            }
            return UniTask.FromResult(new RpcResponseDto<SellResponseDto>
            {
                Success = true,
                StateChanges = Parse(@"{""currency"":{""run_stats"":{},""lifetime_stats"":{}}}"),
                Result = new SellResponseDto
                {
                    SaleType = "bulk",
                    Sold = new[] { new SoldItemDto { EquipmentId = equipmentIds[0] } }
                }
            });
        }
    }

    [Test]
    public void 취소하면_요청_없이_끝나고_확인하는_동안_B02를_멈춘다()
    {
        var states = new List<SaleState>();
        _sellManager.StateChanged += states.Add;
        bool isPausedWhileConfirming = false;
        bool canSellWhileConfirming = true;

        var response = _sellManager.SellAsync(Equipment(50, 0, null), _ =>
        {
            isPausedWhileConfirming = _buffManager.IsTimerPaused;
            canSellWhileConfirming = _sellManager.CanSell;
            return UniTask.FromResult(false);
        }, _ => throw new AssertionException("연출을 재생하면 안 된다.")).GetAwaiter().GetResult();

        Assert.That(response, Is.Null);
        Assert.That(isPausedWhileConfirming, Is.True);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.That(canSellWhileConfirming, Is.False);
        Assert.That(_buffManager.IsTimerPaused, Is.False);
        Assert.That(states, Is.EqualTo(new[] { SaleState.AwaitingConfirmation, SaleState.Idle }));
    }

    [Test]
    public void 판매_확인_도중_새_잠금이_생기면_요청하지_않고_해제_뒤_재입력할_수_있다()
    {
        var item = Equipment(50, 0, null);
        var choice = new UniTaskCompletionSource<bool>();
        var pending = _sellManager.SellAsync(item, _ => choice.Task, null);
        using (_status.LockInput())
        {
            choice.TrySetResult(true);
            Assert.That(pending.GetAwaiter().GetResult(), Is.Null);
            Assert.That(_sellManager.State, Is.EqualTo(SaleState.Idle));
            Assert.That(_buffManager.IsTimerPaused, Is.False);
            Assert.That(_status.IsInputLocked, Is.True);
        }

        int prompts = 0;
        _sellManager.SellAsync(item, _ =>
        {
            prompts++;
            return UniTask.FromResult(false);
        }, null).GetAwaiter().GetResult();
        Assert.That(prompts, Is.EqualTo(1));
        Assert.That(_sellManager.CanSell, Is.True);
    }

    [Test]
    public void 전설과_귀속_효과를_한번에_확인하고_일괄_취소한다()
    {
        var items = new[] { Equipment(50, 0, 0), Equipment(40, 40, 1) };
        _buffManager.ApplyStateChanges(Parse($@"{{""buffs"":[
            {{""source_id"":""SB04"",""equipment_instance_id"":""{items[1].InstanceId}"",""reason"":""STORED""}},
            {{""source_id"":""B04"",""equipment_instance_id"":""{items[0].InstanceId}""}}]}}"));
        int calls = 0;
        var response = _sellManager.SellBatchAsync(items, preview =>
        {
            calls++;
            Assert.That(_buffManager.IsTimerPaused, Is.True);
            Assert.That(preview.LostEffectIds, Is.EquivalentTo(new[] { "B04", "SB04" }));
            Assert.That(preview.Gold, Is.EqualTo(38405));
            Assert.That(preview.Ether, Is.EqualTo(8));
            Assert.That(SaleMessage.GetQuestion(preview.ConfirmLevel, preview.Equipments.Count), Does.Contain("2개"));
            return UniTask.FromResult(false);
        }, null).GetAwaiter().GetResult();

        Assert.That(calls, Is.EqualTo(1));
        Assert.That(response, Is.Null);
        Assert.That(_buffManager.IsTimerPaused, Is.False);
        Assert.That(_sellManager.Preview(items).LostEffectIds.Count, Is.EqualTo(2));
    }

    [Test]
    public void 일괄_요청에서_중복과_활성_장비와_99강을_거절한다()
    {
        EquipmentInstance item = Equipment(15, 0, 0);
        foreach (EquipmentInstance invalid in new[] { item, Equipment(10, 0, null), Equipment(99, 0, 1) })
        {
            var response = _sellManager.SellBatchAsync(new[] { item, invalid }, null, null);
            Assert.That(response.GetAwaiter().GetResult(), Is.Null);
        }
    }

    [Test]
    public void 판매_연출_재초기화는_이전_구독을_제거한다()
    {
        var root = new GameObject();
        try
        {
            var view = root.AddComponent<SellEffectView>();
            var source = root.AddComponent<AudioSource>();
            var serialized = new UnityEditor.SerializedObject(view);
            serialized.FindProperty("_sound").objectReferenceValue = source;
            serialized.FindProperty("_coins").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var play = new PlaySaleEffectUseCase(_sellManager, null, null);
            view.Initialize(play);
            view.Initialize(play);
            var field = typeof(PlaySaleEffectUseCase).GetField(nameof(play.Requested),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var handlers = ((Delegate)field.GetValue(play)).GetInvocationList();
            Assert.That(handlers.Length, Is.EqualTo(1));
            Assert.That(handlers[0].Target, Is.SameAs(view));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 판매_금화_도착점이_없으면_이동을_생략한다()
    {
        var root = new GameObject("판매 연출", typeof(RectTransform));
        try
        {
            var view = root.AddComponent<SellEffectView>();
            var pool = new[] { (RectTransform)root.transform };
            var sale = new SaleSummary(new SellResponseDto { SaleType = "active", TotalGold = 1, TotalEther = 1 },
                new CurrencyBalance(new CurrencySnapshotDto { Gold = 1, Ether = 1 }));
            var pose = typeof(SellEffectView).GetMethod("Pose",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            pose.Invoke(view, new object[] { pool, 1, sale, Vector3.one, 0.5f, false });
            Assert.That(root.transform.position, Is.EqualTo(Vector3.zero));

            // 같은 거래의 에테르는 골드 도착점 없이도 떠오른다.
            pose.Invoke(view, new object[] { pool, 1, sale, Vector3.one, 0.5f, true });
            Assert.Greater(root.transform.position.y, Vector3.one.y);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 백강은_확인창도_열지_않는다()
    {
        var response = _sellManager.SellAsync(Equipment(100, 0, null),
            _ => throw new AssertionException("확인창을 열면 안 된다."), null).GetAwaiter().GetResult();

        Assert.That(response, Is.Null);
        Assert.That(_sellManager.CanSell, Is.True);
    }

    [Test]
    public void 서버_응답으로_연출_값과_재화_변동을_만든다()
    {
        var response = Parse(@"{""sold"":[{""equipment_id"":""a6eb2a92-276d-46e8-85ab-8e8b608e1f7b"",""level"":20,""kind"":""normal"",
            ""base_price"":1500,""bonus_multiplier"":2.1875,""extra_triggered"":false,""gold"":3281,""ether"":4,""consumed_relic_ids"":[]}],
            ""sale_type"":""active"",""total_gold"":3281,""gold_overflow"":0,""total_ether"":1,""ether_overflow"":3,""is_shop_refreshed"":true,
            ""new_legendary_count"":1,""new_equipment_id"":null,""is_combo_reset"":false,""buff_events"":[]}").Deserialize<SellResponseDto>();
        var balance = new CurrencyBalance(new CurrencySnapshotDto { Gold = 5000, Ether = 999 });

        var summary = new SaleSummary(response, balance);

        Assert.That(response.Sold[0].BonusMultiplier, Is.EqualTo(2.1875m));
        Assert.That(summary.HasNewEquipment, Is.False);
        Assert.That(summary.IsShopRefreshed, Is.True);
        Assert.That(summary.Changes[0].Previous, Is.EqualTo(1719));
        Assert.That(summary.Changes[1].Requested, Is.EqualTo(4));
        Assert.That(summary.Changes[1].Overflow, Is.EqualTo(3));
        // 재화 알림이 이 값을 읽을 수 있어야 연출이 이어진다.
        Assert.That(new CurrencyChange(summary.Changes[0]).Reason, Is.EqualTo(CurrencyReason.EquipmentSale));
    }

    private sealed class MovingRelics : RelicManager
    {
        public MovingRelics(MasterDataManager master, RequestStatusManager status) : base(master, null, status) { }

        public UniTaskCompletionSource<RpcResponseDto<MoveRelicResponseDto>> Reply { get; } = new();

        protected override UniTask<RpcResponseDto<MoveRelicResponseDto>> SendMoveAsync(int from, int to) => Reply.Task;
    }

    [TestCase("success")]
    [TestCase("rejected")]
    [TestCase("restored")]
    public void SalePriceRefreshesOnlyAfterRelicMoveApplies(string result)
    {
        var master = CreateMasterData();
        var currency = new CurrencyManager(master);
        var relics = new MovingRelics(master, _status);
        currency.ApplyStateChanges(Parse(@"{""currency"":{""gold"":1000,""run_stats"":{},""lifetime_stats"":{}}}"));
        var sell = new SellManager(null, master, _status, currency, _equipmentManager, relics, _buffManager, null, null);
        var preview = new GetSalePreviewUseCase(sell, _equipmentManager, currency);
        RelicChangesDto Layout(int slot) => new()
        {
            Relics = new[]
            {
                new UserRelicDto { RelicId = "R03", SlotIndex = 0 },
                new UserRelicDto { RelicId = "R15", SlotIndex = slot }
            }
        };
        relics.Apply(Layout(1));
        _equipmentManager.ApplySnapshot(new EquipmentSnapshotDto
        {
            ActiveEquipment = new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = 15 },
            Storage = new List<EquipmentInstanceDto>()
        });
        long displayed = preview.Execute().Gold;
        Assert.AreEqual(755, displayed);
        int updates = 0;
        preview.Changed += () =>
        {
            updates++;
            displayed = preview.Execute().Gold;
        };
        var move = new MoveRelicUseCase(relics).ExecuteAsync(1, 3);
        Assert.AreEqual(0, updates);
        if (result == "restored")
        {
            relics.Apply(Layout(1));
        }
        var changes = JsonSerializer.SerializeToElement(new
        {
            relics = Layout(3).Relics,
            enhance = new { preview = new { cost = 20 } }
        });
        if (result == "success")
        {
            // 공통 요청 관리자가 이동 응답을 반환하기 전에 강화 비용부터 갱신한다.
            currency.SetEnhanceCost(changes.GetProperty("enhance").GetProperty("preview").GetProperty("cost").GetInt64(), false);
            Assert.AreEqual(1, updates);
            Assert.AreEqual(755, displayed);
        }
        relics.Reply.TrySetResult(new RpcResponseDto<MoveRelicResponseDto>
        {
            Success = result != "rejected",
            StateChanges = changes
        });
        var response = move.GetAwaiter().GetResult();
        Assert.AreEqual(result == "success", response?.Success == true);
        Assert.AreEqual(result == "success" ? 656 : 755, preview.Execute().Gold);
        Assert.AreEqual(preview.Execute().Gold, displayed);
        Assert.AreEqual(result == "success" ? 2 : 0, updates);
    }

    // SEL-EX-12, SEL-TC-24
    [Test]
    public void SaleAt995EtherShowsOnlyTheSixLostUnits()
    {
        var master = new MasterDataManager(null, null, null);
        var rule = Rule(CurrencyConfigDto.SystemType, CurrencyConfigDto.ContentId, 0,
            Parse(@"{""max_gold"":99999999999,""max_ether"":999}"));
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(master, new BalanceRuleSet("test", new[] { rule }));
        var notices = new ShowCurrencyChangesUseCase(new CurrencyManager(master));
        var messages = new List<string>();
        notices.NoticeRequested += notice => messages.Add(CurrencyMessage.Get(notice));

        var response = new SellResponseDto { SaleType = "active", TotalEther = 4, EtherOverflow = 6 };
        var summary = new SaleSummary(response, new CurrencyBalance(new CurrencySnapshotDto { Ether = 999 }));
        notices.Execute(summary.Changes);

        Assert.AreEqual(995, summary.Changes[1].Previous);
        Assert.AreEqual(10, summary.Changes[1].Requested);
        Assert.That(messages, Is.EqualTo(new[] { "초과된 에테르 6개가 소멸했습니다." }));
    }

    private static EquipmentInstance Equipment(int level, int initialLevel, int? slot)
    {
        return new EquipmentInstance(new EquipmentInstanceDto
        {
            InstanceId = Guid.NewGuid(),
            CurrentLevel = level,
            InitialLevel = initialLevel,
            HighestLevel = level,
            SlotIndex = slot
        });
    }

    private static UserRelicDto Relic(string id, int slot)
    {
        return new UserRelicDto { RelicId = id, SlotIndex = slot };
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    // 장비와 유물 규칙에 판매 규칙을 더한 기획 데이터
    private static MasterDataManager CreateMasterData()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        string[] equipmentIds =
            { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        List<BalanceRuleDto> rules = equipmentIds
            .SelectMany(id => masterData.Rules.GetAll(EquipmentConfigDto.SystemType, id)).ToList();
        string relicSql = File.ReadAllText(
            Path.Combine(Application.dataPath, "../supabase/migrations/20261222153000_relic_rules.sql"));
        rules.AddRange(Regex.Matches(relicSql, @"'relic', '(\w+)', (\d+), '(\{.*\})'").Select(match =>
            Rule("relic", match.Groups[1].Value, int.Parse(match.Groups[2].Value), Parse(match.Groups[3].Value))));
        rules.Add(Rule(SellConfigDto.SystemType, SellConfigDto.ContentId, 0, JsonSerializer.SerializeToElement(Config)));
        rules.Add(Rule(CurrencyConfigDto.SystemType, CurrencyConfigDto.ContentId, 0,
            Parse(@"{""max_gold"":99999999999,""max_ether"":999}")));
        foreach ((int level, long gold, int ether) in new[]
                 { (10, 230L, 0), (14, 370L, 0), (15, 525L, 1), (50, 38405L, 8), (99, 6889757L, 17) })
        {
            var price = new SellPriceDto { Level = level, BaseSellPrice = gold, BaseEtherReward = ether };
            rules.Add(Rule(SellConfigDto.SystemType, SellPriceDto.ContentId, level, JsonSerializer.SerializeToElement(price)));
        }

        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .GetSetMethod(true).Invoke(masterData, new object[] { new BalanceRuleSet("test", rules) });
        return masterData;
    }

    private static BalanceRuleDto Rule(string systemType, string contentId, int level, JsonElement data)
    {
        return new BalanceRuleDto { SystemType = systemType, ContentId = contentId, RuleLevel = level, RuleData = data };
    }
}
