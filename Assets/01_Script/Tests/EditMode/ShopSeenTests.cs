using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

// SHP-07: 상점에서 확인한 상품의 NEW를 주기 저장으로 끈다.
public class ShopSeenTests
{
    private double _nowMs;
    private ShopManager _shop;
    private RunManager _runManager;
    private PlayTimeManager _playTime;
    private FakeRunRepository _runs;
    private FakeShopRepository _server;
    private FakePlayStateRepository _saves;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        MasterDataManager masterData = CreateMasterData();
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => _nowMs));
        var equipment = new EquipmentManager(masterData);
        var currency = new CurrencyManager(masterData);
        var relics = new RelicManager(masterData, null, status);
        var synergy = new SynergyManager(masterData, relics);
        _server = new FakeShopRepository();
        _shop = new ShopManager(_server, masterData, status, currency, relics, synergy, buffs);
        var runState = new RunStateManager(currency, equipment, relics, synergy, buffs, _shop);
        var sell = new SellManager(null, masterData, status, currency, equipment, relics, buffs, _shop, runState);
        var runVersion = new RunVersion();
        var requests = new GameRequestManager(null, null, null, runVersion);
        var enhance = new EnhanceManager(
            null, masterData, requests, status, currency, equipment, buffs, sell, runState, () => _nowMs);
        _runs = new FakeRunRepository { BalanceVersionId = masterData.Rules.VersionId };
        _runManager = new RunManager(_runs, runVersion, masterData, requests, status, buffs, enhance, runState);
        _saves = new FakePlayStateRepository();
        _playTime = new PlayTimeManager(
            _saves, _runManager, buffs, status, new PausableClock(() => _nowMs), shop: _shop);
    }

    [Test]
    public void 확인한_버전을_다음_저장에_한_번만_보낸다()
    {
        Enter(Shop(7, true));
        Assert.That(SaveSeen(), Is.Null);

        new OpenShopUseCase(_shop).MarkSeen(7);
        Assert.That(_shop.Snapshot.HasNew, Is.False);
        _nowMs += 5000;
        _playTime.SaveIfDue();
        Assert.That(_saves.Sent.Last().Shop.SeenVersion, Is.EqualTo(7));
        Assert.That(JsonSerializer.Serialize(_saves.Sent.Last()), Does.Contain(@"""shop"":{""seen_version"":7}"));

        _shop.MarkSeen(7);
        Assert.That(SaveSeen(), Is.Null);
    }

    [Test]
    public void NEW가_없거나_버전이_다르면_확인하지_않는다()
    {
        _shop.MarkSeen(1);
        Enter(Shop(7, false));
        _shop.MarkSeen(7);
        _shop.Restore(Shop(8, true));
        _shop.MarkSeen(7);

        Assert.That(_shop.Snapshot.HasNew, Is.True);
        Assert.That(SaveSeen(), Is.Null);
    }

    [Test]
    public void 저장에_실패하면_다음_저장에_다시_보낸다()
    {
        Enter(Shop(7, true));
        _shop.MarkSeen(7);
        _saves.IsSaved = false;
        Assert.That(SaveSeen(), Is.EqualTo(7));

        _saves.IsSaved = true;
        Assert.That(SaveSeen(), Is.EqualTo(7));
        Assert.That(SaveSeen(), Is.Null);
    }

    [Test]
    public void 보내는_동안_확인한_새_상품은_다음_저장에_남긴다()
    {
        Enter(Shop(7, true));
        _shop.MarkSeen(7);
        _saves.Pending = new UniTaskCompletionSource<bool>();
        UniTaskCompletionSource<bool> first = _saves.Pending;
        UniTask<bool> saving = _playTime.SaveAsync();
        _shop.Restore(Shop(8, true));
        _shop.MarkSeen(8);
        _saves.Pending = null;
        first.TrySetResult(true);

        Assert.That(saving.GetAwaiter().GetResult(), Is.True);
        Assert.That(SaveSeen(), Is.EqualTo(8));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 확인_전에_만든_늦은_응답은_NEW를_되살리지_않고_새_상품은_켠다(bool isSaved)
    {
        Enter(Shop(7, true));
        _shop.MarkSeen(7);
        if (isSaved)
        {
            SaveSeen();
        }

        _shop.Restore(Shop(7, true));
        Assert.That(_shop.Snapshot.HasNew, Is.False);
        _shop.Restore(Shop(8, true));
        Assert.That(_shop.Snapshot.HasNew, Is.True);
    }

    // 잠금은 상품 버전을 올리지 않으므로 확인을 저장하기 전의 응답에는 같은 버전의 NEW가 켜져 있다.
    [Test]
    public void 잠금_응답은_확인한_상품의_NEW를_되살리지_않는다()
    {
        Enter(Shop(7, true));
        Assert.That(_shop.SetOpen(true), Is.True);
        _shop.MarkSeen(7);
        ShopStateDto locked = Shop(7, true);
        locked.Slots[0].IsLocked = true;
        _server.Shop = locked;

        Assert.That(_shop.ToggleAsync(7, _shop.Snapshot.Slots[0], null).GetAwaiter().GetResult().Success, Is.True);
        Assert.That(_shop.Snapshot.Slots[0].IsLocked, Is.True);
        Assert.That(_shop.Snapshot.HasNew, Is.False);
        Assert.That(SaveSeen(), Is.EqualTo(7));
    }

    [Test]
    public void 회차를_나가면_확인을_잊고_같은_버전도_서버_값을_따른다()
    {
        Enter(Shop(7, true));
        _shop.MarkSeen(7);
        _saves.Pending = new UniTaskCompletionSource<bool>();
        UniTaskCompletionSource<bool> late = _saves.Pending;
        UniTask<bool> saving = _playTime.SaveAsync();
        _saves.Pending = null;
        _runManager.Leave();

        Enter(Shop(7, true));
        Assert.That(_shop.Snapshot.HasNew, Is.True);
        _shop.MarkSeen(7);
        // 이전 회차의 늦은 성공이 새 회차의 확인을 지우지 않는다.
        late.TrySetResult(true);
        saving.GetAwaiter().GetResult();
        Assert.That(SaveSeen(), Is.EqualTo(7));
    }

    private long? SaveSeen()
    {
        _playTime.SaveAsync().GetAwaiter().GetResult();
        return _saves.Sent.Last().Shop?.SeenVersion;
    }

    private void Enter(ShopStateDto shop)
    {
        _runs.Shop = shop;
        _runManager.ResumeAsync().GetAwaiter().GetResult();
    }

    private static ShopStateDto Shop(long version, bool hasNew)
    {
        return new ShopStateDto
        {
            ShopVersion = version,
            HasNew = hasNew,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
        };
    }

    private static MasterDataManager CreateMasterData()
    {
        MasterDataManager masterData = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        List<BalanceRuleDto> rules = keys.SelectMany(key => masterData.Rules.GetAll("equipment", key)).ToList();
        rules.Add(new BalanceRuleDto
        {
            SystemType = "shop",
            ContentId = "shop_config",
            RuleData = JsonSerializer.SerializeToElement(new { slot_count = 3, max_locked_count = 1 })
        });
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules))
            .SetValue(masterData, new BalanceRuleSet(masterData.Rules.VersionId, rules));
        return masterData;
    }

    private class FakeShopRepository : ShopRepository
    {
        public FakeShopRepository() : base(null)
        {
        }

        public ShopStateDto Shop { get; set; }

        public override UniTask<RpcResponseDto<ShopResponseDto>> ToggleAsync(long version, ShopSlotDto slot)
        {
            return UniTask.FromResult(new RpcResponseDto<ShopResponseDto>
            {
                Success = true,
                StateChanges = JsonSerializer.SerializeToElement(new { shop = Shop })
            });
        }
    }

    private class FakePlayStateRepository : PlayStateRepository
    {
        public FakePlayStateRepository() : base(null)
        {
        }

        public List<PlayStateDto> Sent { get; } = new();
        public bool IsSaved { get; set; } = true;
        public UniTaskCompletionSource<bool> Pending { get; set; }

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            Sent.Add(state);
            return Pending?.Task ?? UniTask.FromResult(IsSaved);
        }
    }

    private class FakeRunRepository : RunRepository
    {
        public FakeRunRepository() : base(null)
        {
        }

        public string BalanceVersionId { get; set; }
        public ShopStateDto Shop { get; set; }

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
                StateChanges = JsonSerializer.SerializeToElement(new
                {
                    storage = new object[5],
                    active_equipment = new { instance_id = Guid.NewGuid(), current_level = 3 },
                    buffs = new object[0],
                    run = new { forge_stage = 3 },
                    shop = Shop
                })
            });
        }
    }
}
