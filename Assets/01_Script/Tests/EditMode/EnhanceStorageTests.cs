using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

// 서버 판정은 고정하고, 응답이 실제 강화·보관함·판매·상점 관리자 사이에서 전달되는 과정을 검사한다.
public class EnhanceStorageTests
{
    private readonly Guid _active = Guid.NewGuid();
    private RequestStatusManager _status;
    private EquipmentManager _equipment;
    private BuffManager _buffs;
    private ShopManager _shop;
    private SellManager _sell;
    private EnhanceManager _enhance;
    private StorageManager _storage;
    private Enhancement _response;
    private Exchange _exchange;

    [SetUp]
    public void SetUp()
    {
        var master = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        var rules = keys.SelectMany(key => master.Rules.GetAll("equipment", key)).ToList();
        rules.Add(Rule("equipment", "storage_config", new { slot_count = 5 }));
        rules.Add(Rule("shop", "shop_config", new { slot_count = 3, max_locked_count = 1 }));
        rules.Add(Rule("enhancement", "enhance_config", new { min_target_level = 1, max_target_level = 99 }));
        rules.Add(Rule("enhancement", "enhance_combo_tiers", new { min_combo = 0, tier = 0 }));
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, new BalanceRuleSet("test", rules));

        _status = new RequestStatusManager();
        _equipment = new EquipmentManager(master);
        _buffs = new BuffManager(_status, new BuffTimer(() => 0));
        var currency = new CurrencyManager(master);
        var relics = new RelicManager(master, null, _status);
        var synergy = new SynergyManager(master, relics);
        _shop = new ShopManager(null, master, _status, currency, relics, synergy, _buffs);
        var run = new RunStateManager(currency, _equipment, relics, synergy, _buffs, _shop);
        _sell = new SellManager(null, master, _status, currency, _equipment, relics, _buffs, _shop, run);
        _response = new Enhancement();
        _enhance = new EnhanceManager(_response, master, new GameRequestManager(null, null, null, null),
            _status, currency, _equipment, _buffs, _sell, run, () => 0);
        _exchange = new Exchange(_enhance);
        _storage = new StorageManager(_exchange, master, _equipment, _buffs, _sell, _shop, currency, relics, synergy, _status);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TargetCrossingAppliesEquipmentAndShopAfterStrike(bool full)
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 10, i)).ToArray();
        if (!full)
        {
            items[1] = null;
            items[4] = null;
        }

        var original = items.Select(item => item?.InstanceId).ToArray();
        Restore(14, items);
        Assert.AreEqual(full, _enhance.WarnsAutoSale(15));
        Assert.IsFalse(_enhance.WarnsAutoSale(99));
        Guid next = Guid.NewGuid();
        var action = new EnhanceAutoActionDto { Type = full ? "sold" : "stored", NewEquipmentId = next };
        var changes = Changes(next, 0, items);
        if (full)
        {
            action.Sale = new SellResponseDto { SaleType = "auto", NewEquipmentId = next, TotalEther = 1, IsShopRefreshed = true };
            changes["shop"] = new ShopStateDto
            {
                ShopVersion = 2,
                HasNew = true,
                Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
            };
        }
        else
        {
            Assert.AreEqual(1, _storage.Slots.FirstEmpty);
            items[1] = Item(_active, 15, 1);
            action.StoredEquipmentId = _active;
            action.SlotIndex = 1;
        }

        _response.Response = Success(14, action, changes);
        int refreshes = 0;
        _shop.Changed += () => refreshes++;
        var strike = new UniTaskCompletionSource();
        var reveal = new UniTaskCompletionSource();
        EnhancePresentationPlan plan = null;
        var task = _enhance.EnhanceAsync(_ => strike.Task, result =>
        {
            plan = result;
            return reveal.Task;
        });
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.AreEqual(0, refreshes);
        Assert.IsFalse(_storage.Available);
        strike.TrySetResult();
        Assert.AreEqual(next, _equipment.Active.InstanceId);
        Assert.AreEqual(!full, plan.IsAutoStored);
        Assert.AreEqual(full, plan.AutoSale != null);
        Assert.AreEqual(full ? 1 : 0, refreshes);
        Assert.AreEqual(ShopState.Closed, _shop.State);
        if (full)
        {
            Assert.AreEqual(2, _shop.Snapshot.ShopVersion);
            Assert.AreEqual(1, plan.AutoSale.TotalEther);
        }
        else
        {
            original[1] = _active;
            Assert.AreEqual(15, _storage.Slots[1].CurrentLevel);
        }

        CollectionAssert.AreEqual(original, _equipment.Storage.Select(item => item?.InstanceId));
        Assert.IsTrue(_buffs.IsTimerPaused);
        reveal.TrySetResult();
        task.GetAwaiter().GetResult();
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_storage.Slots.CanStore);
    }

    [Test]
    public void ReachingAndReequippingFinalItemRequiresFinalInputEachTime()
    {
        Guid lower = Guid.NewGuid();
        var items = new EquipmentInstanceDto[5];
        items[2] = Item(lower, 15, 2);
        Restore(98, items);
        _response.Response = Success(98, new EnhanceAutoActionDto { Type = "paused" }, Changes(_active, 99, items));
        _enhance.EnhanceAsync(_ => UniTask.CompletedTask, _ => UniTask.CompletedTask).GetAwaiter().GetResult();
        AssertFinal();
        Swap(lower, 15, Item(_active, 99, 2));
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(true));
        Assert.IsEmpty(_storage.Slots.BulkCandidates);
        Swap(_active, 99, Item(lower, 15, 2));
        AssertFinal();
        Assert.AreEqual(15, _enhance.TargetLevel);
    }

    private void AssertFinal()
    {
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(true));
        Assert.IsTrue(_storage.Slots.CanStore);
    }

    private void Swap(Guid id, int level, EquipmentInstanceDto stored)
    {
        var items = new EquipmentInstanceDto[5];
        items[2] = stored;
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(id, level, items));
        var confirm = new UniTaskCompletionSource<bool>();
        var animation = new UniTaskCompletionSource();
        var task = _storage.SwapAsync(2, _ => confirm.Task, _ => animation.Task);
        AssertBlocked();
        confirm.TrySetResult(true);
        Assert.AreEqual(id, _equipment.Active.InstanceId);
        AssertBlocked();
        animation.TrySetResult();
        Assert.IsTrue(task.GetAwaiter().GetResult().Success);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_sell.CanSell);
    }

    private void AssertBlocked()
    {
        Assert.IsTrue(_buffs.IsTimerPaused);
        Assert.IsFalse(_sell.CanSell);
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(true));
    }

    private void Restore(int level, EquipmentInstanceDto[] items)
    {
        _equipment.ApplySnapshot(new EquipmentSnapshotDto { ActiveEquipment = Item(_active, level), Storage = items.ToList() });
        _enhance.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            enhance = new { target_level = 15, target_enabled = true, preview = new { is_affordable = true } }
        }));
    }

    private static EquipmentInstanceDto Item(Guid id, int level, int? slot = null)
    {
        return new EquipmentInstanceDto { InstanceId = id, CurrentLevel = level, SlotIndex = slot, StoredOrder = slot };
    }

    private static Dictionary<string, object> Changes(Guid id, int level, EquipmentInstanceDto[] items)
    {
        return new Dictionary<string, object>
        {
            ["active_equipment"] = Item(id, level),
            ["storage"] = items,
            ["synergy"] = new { pending = Array.Empty<object>() },
            ["enhance"] = new
            {
                combo = 0,
                paused_equipment_id = level == 99 ? id : (Guid?)null,
                preview = new { cost = 0, is_free = level == 99, is_affordable = true }
            }
        };
    }

    private RpcResponseDto<EnhanceResultDto> Success(int level, EnhanceAutoActionDto action, object changes)
    {
        return new RpcResponseDto<EnhanceResultDto>
        {
            Success = true,
            StateChanges = JsonSerializer.SerializeToElement(changes),
            Result = new EnhanceResultDto
            {
                EquipmentId = _active,
                LevelBefore = level,
                LevelAfter = level + 1,
                InitialResult = "success",
                AutoAction = action,
                Evolution = new EnhanceEvolutionDto { FirstReachedIndices = Array.Empty<int>() },
                Special = new EnhanceSpecialDto { Boundaries = Array.Empty<int>() }
            }
        };
    }

    private static BalanceRuleDto Rule(string system, string key, object data)
    {
        return new BalanceRuleDto { SystemType = system, ContentId = key, RuleData = JsonSerializer.SerializeToElement(data) };
    }

    private class Enhancement : EnhanceRepository
    {
        public Enhancement() : base(null)
        {
        }

        public RpcResponseDto<EnhanceResultDto> Response { get; set; }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(Guid equipmentId, BuffTimerSampleDto buffTimer)
        {
            return UniTask.FromResult(Response);
        }
    }

    private class Exchange : StorageRepository
    {
        private readonly EnhanceManager _enhance;

        public Exchange(EnhanceManager enhance) : base(null)
        {
            _enhance = enhance;
        }

        public JsonElement Changes { get; set; }

        public override UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
        {
            // 공통 요청 관리자가 보관함 응답을 넘기는 순서를 재현한다.
            _enhance.ApplyStateChanges(Changes);
            return UniTask.FromResult(new RpcResponseDto<StorageResponseDto>
            {
                Success = true,
                StateChanges = Changes,
                Result = new StorageResponseDto { Action = "swap", SlotIndex = slot }
            });
        }
    }
}
