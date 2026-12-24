using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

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
    private CurrencyManager _currency;
    private Enhancement _response;
    private Exchange _exchange;
    private BatchSale _batch;
    private RunStateManager _runState;
    private MasterDataManager _master;
    private GameRequestManager _requests;
    private RunVersion _version;
    private double _nowMs;

    [SetUp]
    public void SetUp()
    {
        _nowMs = 0;
        var master = EquipmentTestData.CreateMasterData();
        string[] keys = { EquipmentConfigDto.ContentId, EquipmentDefinitionDto.ContentId, EquipmentGradeDto.ContentId };
        var rules = keys.SelectMany(key => master.Rules.GetAll("equipment", key)).ToList();
        rules.Add(Rule("equipment", "storage_config", new { slot_count = 5 }));
        rules.Add(Rule("currency", "currency_config", new { max_gold = 99999999999, max_ether = 999 }));
        rules.Add(Rule("relic", "relic_config", new { slot_count = 5 }));
        rules.Add(Rule("relic", "relic_effects", new { relic_id = "R01" }));
        rules.Add(Rule(SellConfigDto.SystemType, SellConfigDto.ContentId, new SellConfigDto
        {
            ConfirmLevel = 50,
            SpecialConfirmLevel = 99,
            MaxSellLevel = 99,
            MaxSaleMultiplier = 3,
            MaxBulkSaleCount = 5
        }));
        var price = Rule(SellConfigDto.SystemType, SellPriceDto.ContentId,
            new SellPriceDto { Level = 50, BaseSellPrice = 38405, BaseEtherReward = 8 });
        price.RuleLevel = 50;
        rules.Add(price);
        rules.Add(Rule("shop", "shop_config", new { slot_count = 3, max_locked_count = 1 }));
        rules.Add(Rule("codex", "codex_config", new { category_seconds = 3, complete_seconds = 5 }));
        rules.Add(Rule("enhancement", "enhance_config", new { min_target_level = 1, max_target_level = 99 }));
        rules.Add(Rule("enhancement", "enhance_combo_tiers", new { min_combo = 0, tier = 0 }));
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, new BalanceRuleSet("test", rules));

        _status = new RequestStatusManager();
        _equipment = new EquipmentManager(master);
        _buffs = new BuffManager(_status, new BuffTimer(() => _nowMs));
        var currency = new CurrencyManager(master);
        _currency = currency;
        var relics = new RelicManager(master, null, _status);
        var synergy = new SynergyManager(master, relics);
        _shop = new ShopManager(null, master, _status, currency, relics, synergy, _buffs);
        var run = new RunStateManager(currency, _equipment, relics, synergy, _buffs, _shop);
        _master = master;
        _runState = run;
        _version = new RunVersion();
        _requests = new GameRequestManager(null, null, null, _version);
        _batch = new BatchSale();
        _sell = new SellManager(_batch, master, _status, currency, _equipment, relics, _buffs, _shop, run);
        _response = new Enhancement();
        _enhance = new EnhanceManager(_response, master, _requests,
            _status, currency, _equipment, _buffs, _sell, run, () => 0);
        _exchange = new Exchange(_enhance);
        _storage = new StorageManager(_exchange, master, _equipment, _buffs, _sell, _shop, currency, relics, synergy, _status);
    }

    [TestCase(false, 15)]
    [TestCase(false, 17)]
    [TestCase(true, 15)]
    public void TargetCrossingAppliesEquipmentAndShopAfterStrike(bool full, int reached)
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
            items[1] = Item(_active, reached, 1);
            action.StoredEquipmentId = _active;
            action.SlotIndex = 1;
        }

        _response.Response = Success(14, action, changes);
        _response.Response.Result.LevelAfter = reached;
        _response.Response.Result.InitialResult = reached > 15 ? "great_success" : "success";
        int refreshes = 0;
        _shop.Changed += () => refreshes++;
        var strike = new UniTaskCompletionSource();
        var reveal = new UniTaskCompletionSource();
        EnhancePresentationPlan plan = null;
        var task = _enhance.EnhanceAsync(null, _ => strike.Task, result =>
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
            Assert.AreEqual(reached, _storage.Slots[1].CurrentLevel);
        }

        CollectionAssert.AreEqual(original, _equipment.Storage.Select(item => item?.InstanceId));
        Assert.IsTrue(_buffs.IsTimerPaused);
        reveal.TrySetResult();
        task.GetAwaiter().GetResult();
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_storage.Slots.CanStore);
    }

    [TestCase(false, EquipmentEffect.NewEquipmentAfterSale)]
    [TestCase(true, EquipmentEffect.NewEquipment)]
    public void TransferDropsActiveItemOnceAndWaitsForLanding(bool swap, EquipmentEffect expected)
    {
        var next = Guid.NewGuid();
        var items = new EquipmentInstanceDto[5];
        items[0] = swap ? Item(next, 15, 0) : null;
        Restore(15, items);
        items[0] = Item(_active, 15, 0);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(next, 15, items));
        var effects = new PlayEquipmentEffectUseCase(_equipment);
        var landing = new UniTaskCompletionSource();
        var drops = new List<EquipmentEffect>();
        effects.Requested += effect =>
        {
            Assert.AreEqual(next, effects.ActiveId, "새 활성 장비를 반영한 뒤 떨어뜨린다.");
            drops.Add(effect);
            return landing.Task;
        };
        int plays = 0;
        UniTask Play(StorageResponseDto result)
        {
            plays++;
            return UniTask.CompletedTask;
        }
        var pending = swap
            ? new SwapEquipmentUseCase(_storage, effects).ExecuteAsync(0, _ => UniTask.FromResult(true), Play)
            : new StoreEquipmentUseCase(_storage, effects).ExecuteAsync(0, Play);
        CollectionAssert.AreEqual(new[] { expected }, drops);
        Assert.AreEqual(1, plays);
        AssertBlocked();
        landing.TrySetResult();
        Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void EqualLevelSwapAfterCancelExchangesFirstSlotIdsOnce()
    {
        var target = Guid.NewGuid();
        var items = new EquipmentInstanceDto[5];
        items[0] = Item(target, 1, 0);
        Restore(1, items);
        var swap = new SwapEquipmentUseCase(_storage);
        var confirm = new UniTaskCompletionSource<bool>();
        var animation = new UniTaskCompletionSource();
        int plays = 0;
        UniTask<RpcResponseDto<StorageResponseDto>> Attempt() => swap.ExecuteAsync(0, view =>
        {
            Assert.AreEqual(target, view.Items[0].InstanceId);
            return confirm.Task;
        }, result =>
        {
            plays++;
            Assert.AreEqual(0, result.SlotIndex);
            Assert.AreEqual(_active, result.StoredEquipmentId);
            return animation.Task;
        });

        using (_storage.Pause())
        {
            var first = Attempt();
            confirm.TrySetResult(false);
            Assert.IsNull(first.GetAwaiter().GetResult());
            Assert.AreEqual(0, _exchange.SwapCalls);
            Assert.AreEqual(_active, _equipment.Active.InstanceId);
            Assert.AreEqual(target, _storage.Slots[0].InstanceId);
            Assert.IsTrue(_storage.Available);

            items[0] = Item(_active, 1, 0);
            _exchange.Changes = JsonSerializer.SerializeToElement(Changes(target, 1, items));
            confirm = new UniTaskCompletionSource<bool>();
            var retry = Attempt();
            Assert.IsNull(Attempt().GetAwaiter().GetResult());
            Assert.IsTrue(confirm.TrySetResult(true));
            Assert.IsFalse(confirm.TrySetResult(true));
            Assert.IsNull(Attempt().GetAwaiter().GetResult());
            Assert.AreEqual(target, _equipment.Active.InstanceId);
            Assert.AreEqual(_active, _storage.Slots[0].InstanceId);
            Assert.AreEqual(4, _storage.Slots.EmptyCount);
            Assert.AreEqual(1, plays);
            Assert.AreEqual(1, _exchange.SwapCalls);
            animation.TrySetResult();
            Assert.IsTrue(retry.GetAwaiter().GetResult().Success);
            Assert.IsTrue(_storage.Available);
            Assert.IsTrue(_buffs.IsTimerPaused);
        }
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void RackRefreshesFiveLabelsAndDetailsAfterSwapAndResume()
    {
        var lower = Guid.NewGuid();
        var final = Guid.NewGuid();
        var slots = new EquipmentInstanceDto[5];
        slots[0] = Item(lower, 10, 0);
        slots[4] = Item(final, 99, 4);
        Restore(10, slots);
        var input = new ResolveStorageInputUseCase(_storage);
        var labels = new List<string[]>();
        void Capture()
        {
            labels.Add(input.View.Items.Select((item, i) => StorageSlotView.SlotLabel(i, item, true)).ToArray());
        }
        Capture();
        input.Changed += Capture;
        var before = input.View.Items[4];
        StringAssert.StartsWith($"+99 {before.Name}\n", SaleMessage.GetEquipments(new[] { before }));
        CollectionAssert.AreEqual(new[] { lower }, input.View.Slots.BulkCandidates);

        slots[4] = Item(_active, 10, 4);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(final, 99, slots));
        var swap = _storage.SwapAsync(4, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask);
        Assert.IsTrue(swap.GetAwaiter().GetResult().Success);
        var after = input.View.Items[4];
        Assert.AreEqual(_active, after.InstanceId);
        Assert.AreNotEqual(before.AssetKey, after.AssetKey);
        StringAssert.StartsWith($"+10 {after.Name}\n", SaleMessage.GetEquipments(new[] { after }));
        CollectionAssert.AreEquivalent(new[] { lower, _active }, input.View.Slots.BulkCandidates);

        var saved = new SavedRun { Snapshot = _exchange.Changes };
        var runs = new RunManager(saved, _version, _master, _requests, _status, _buffs, _enhance, _runState);
        runs.ResumeAsync().GetAwaiter().GetResult();
        Assert.AreEqual(_active, input.View.Items[4].InstanceId);
        slots[4] = null;
        saved.Snapshot = JsonSerializer.SerializeToElement(Changes(final, 99, slots));
        runs.ResumeAsync().GetAwaiter().GetResult();
        Assert.IsNull(input.View.Items[4]);
        CollectionAssert.AreEqual(new[] { lower }, input.View.Slots.BulkCandidates);
        CollectionAssert.AreEqual(new[] { "1  +10", "2  빈칸", "3  빈칸", "4  빈칸", "5  +99" }, labels[0]);
        CollectionAssert.AreEqual(new[] { "1  +10", "2  빈칸", "3  빈칸", "4  빈칸", "5  +10" }, labels[1]);
        CollectionAssert.AreEqual(labels[1], labels[2]);
        CollectionAssert.AreEqual(new[] { "1  +10", "2  빈칸", "3  빈칸", "4  빈칸", "5  빈칸" }, labels[3]);
    }

    [Test]
    public void RackClearsSingleAndBulkSelectionWhenEquipmentChanges()
    {
        var slots = new EquipmentInstanceDto[5];
        var final = Guid.NewGuid();
        slots[0] = Item(Guid.NewGuid(), 10, 0);
        slots[4] = Item(final, 99, 4);
        Restore(10, slots);
        var root = new UnityEngine.GameObject("RackSelectionTest");
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<StorageSlotBarView>();
            var input = new ResolveStorageInputUseCase(_storage);
            var bulk = new BulkSellUseCase(_sell, _equipment, null);
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(StorageSlotBarView);
            type.GetField("_input", Fields).SetValue(bar, input);
            type.GetField("_bulk", Fields).SetValue(bar, bulk);
            type.GetField("_slots", Fields).SetValue(bar, Array.Empty<StorageSlotView>());
            var selected = type.GetField("_selected", Fields);
            void Select(int slot) => type.GetMethod("Select", Fields).Invoke(bar, new object[] { slot });
            input.Changed += () => type.GetMethod("ResetView", Fields).Invoke(bar, null);

            Select(0);
            Select(4);
            Assert.IsEmpty(bulk.SelectedIds);
            Assert.AreEqual(4, selected.GetValue(bar));
            slots[4] = Item(_active, 10, 4);
            _exchange.Changes = JsonSerializer.SerializeToElement(Changes(final, 99, slots));
            var swap = _storage.SwapAsync(4, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask);
            Assert.IsTrue(swap.GetAwaiter().GetResult().Success);
            Assert.AreEqual(-1, selected.GetValue(bar));

            Select(0);
            Select(4);
            Assert.AreEqual(2, bulk.SelectedIds.Count);
            slots[4] = null;
            var saved = new SavedRun { Snapshot = JsonSerializer.SerializeToElement(Changes(final, 99, slots)) };
            var runs = new RunManager(saved, _version, _master, _requests, _status, _buffs, _enhance, _runState);
            runs.ResumeAsync().GetAwaiter().GetResult();
            Assert.IsEmpty(bulk.SelectedIds);
            Select(4);
            Assert.AreEqual(-1, selected.GetValue(bar));
            Select(0);
            Assert.AreEqual(0, selected.GetValue(bar));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ReachingAndReequippingFinalItemRequiresFinalInputEachTime()
    {
        Guid lower = Guid.NewGuid();
        var items = new EquipmentInstanceDto[5];
        items[2] = Item(lower, 15, 2);
        Restore(98, items);
        _response.Response = Success(98, new EnhanceAutoActionDto { Type = "paused" }, Changes(_active, 99, items));
        _enhance.EnhanceAsync(null, _ => UniTask.CompletedTask, _ => UniTask.CompletedTask).GetAwaiter().GetResult();
        AssertFinal();
        Swap(lower, 15, Item(_active, 99, 2));
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(true));
        Assert.IsEmpty(_storage.Slots.BulkCandidates);
        Swap(_active, 99, Item(lower, 15, 2));
        AssertFinal();
        Assert.AreEqual(15, _enhance.TargetLevel);
    }

    private RunManager ResumeWithShop()
    {
        var runs = CreateWithShop();
        runs.ResumeAsync().GetAwaiter().GetResult();
        return runs;
    }

    private RunManager CreateWithShop()
    {
        var changes = Changes(_active, 15, new EquipmentInstanceDto[5]);
        changes["shop"] = new ShopStateDto
        {
            ShopVersion = 1,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
        };
        var source = new SavedRun { Snapshot = JsonSerializer.SerializeToElement(changes) };
        return new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
    }

    private sealed class FailedRecovery : GameFlowRepository
    {
        public FailedRecovery() : base(null) { }

        public RecoveryActionDto Action { get; private set; }
        public RpcResponseDto<RecoveryCheckDto> Reply { get; set; }

        public override UniTask<RpcResponseDto<RecoveryCheckDto>> CheckRecoveryAsync(RecoveryActionDto action)
        {
            Action = action;
            return UniTask.FromResult(Reply);
        }
    }

    [TestCase("purchase")]
    [TestCase("replace")]
    [TestCase("refresh")]
    public void UnverifiedLastChanceStopsShopAction(string operation)
    {
        var runs = ResumeWithShop();
        var server = new FailedRecovery();
        if (operation == "replace")
        {
            server.Reply = new RpcResponseDto<RecoveryCheckDto> { Success = false, Result = new RecoveryCheckDto() };
        }
        else if (operation == "refresh")
        {
            server.Reply = new RpcResponseDto<RecoveryCheckDto> { Success = true };
        }

        var flow = new GameFlowManager(server, _requests, runs, _runState, _status);
        var open = new OpenShopUseCase(_shop);
        Assert.IsTrue(open.ExecuteAsync(true).GetAwaiter().GetResult());
        var root = new UnityEngine.GameObject("ShopCheckTest");
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var view = root.AddComponent<ShopPopupView>();
            void Set(string key, object value) => typeof(ShopPopupView).GetField(key, Fields).SetValue(view, value);
            Set("_open", open);
            Set("_lastChance", new CheckLastChanceUseCase(flow));
            Set("_replace", root.AddComponent<ShopReplaceView>());
            Set("_data", new ShopViewData { Version = 1, Free = 1 });
            Set("_buy", new PurchaseRelicUseCase(_shop));
            Set("_redraw", new RefreshShopUseCase(_shop));
            Set("_effects", root.AddComponent<ShopEffectView>());
            var states = new List<ShopState>();
            _shop.StateChanged += states.Add;
            bool refresh = operation == "refresh";
            var method = typeof(ShopPopupView).GetMethod(refresh ? "RefreshAsync" : "PurchaseAsync", Fields);
            var slot = _shop.Snapshot.Slots[1];
            var move = new RelicMovePreview { Removed = new UserRelicDto { SlotIndex = 2 } };
            var target = operation == "replace" ? new ShopReplacement(move, 1, 1, 999) : null;
            var args = refresh ? null : new object[] { 1L, slot, target };
            ((UniTask)method.Invoke(view, args)).GetAwaiter().GetResult();

            Assert.AreEqual(refresh ? RecoveryActionDto.RefreshShop : RecoveryActionDto.PurchaseRelic, server.Action.Type);
            Assert.AreEqual(refresh ? null : slot.RelicId, server.Action.RelicId);
            Assert.AreEqual(refresh ? (int?)null : slot.SlotIndex, server.Action.SlotIndex);
            Assert.AreEqual(target?.Move.Removed.SlotIndex, server.Action.ReplaceRelicSlot);
            // 판정만 요청하고 구매·갱신 요청으로 다시 진입하지 않는다.
            CollectionAssert.AreEqual(new[] { ShopState.Requesting, ShopState.Idle }, states);
            Assert.IsTrue(open.CanInteract);
        }
        finally
        {
            open.DetachView();
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // 실제 재생 예약 없이 각 레이어의 기준 음량과 믹스만 준비한다.
    private static ForgeMusicView PrepareMusic(UnityEngine.GameObject root, out ForgeMusicMix mix,
        out UnityEngine.AudioSource[] tracks)
    {
        var music = root.AddComponent<ForgeMusicView>();
        object Field(string key) => typeof(ForgeMusicView).GetField(key, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(music);
        tracks = (UnityEngine.AudioSource[])Field("_playing");
        var volumes = (float[])Field("_volumes");
        mix = (ForgeMusicMix)Field("_mix");
        mix.Show(1, false);
        for (int i = 0; i < tracks.Length; i++)
        {
            tracks[i] = root.AddComponent<UnityEngine.AudioSource>();
            volumes[i] = 0.8f - (0.05f * i);
            tracks[i].volume = volumes[i] * mix.Level(i);
        }
        return music;
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LeavingWithShopOpenReleasesPopupAndAllowsResume(bool disableFirst)
    {
        var runs = ResumeWithShop();
        var leave = new LeaveRunUseCase(runs);
        var root = new UnityEngine.GameObject("ShopExitTest");
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var view = root.AddComponent<ShopPopupView>();
            var music = PrepareMusic(root, out var mix, out var tracks);
            var popup = new UnityEngine.GameObject("Shop");
            popup.transform.SetParent(root.transform);
            popup.SetActive(false);
            var replace = new UnityEngine.GameObject("Replacement");
            replace.transform.SetParent(popup.transform);
            var open = new OpenShopUseCase(_shop);
            typeof(ShopPopupView).GetMethod("BindLifetime", Fields).Invoke(view, new object[] { open, leave });
            void Set(string key, object value) => typeof(ShopPopupView).GetField(key, Fields).SetValue(view, value);
            Set("_popup", popup);
            Set("_replace", replace.AddComponent<ShopReplaceView>());
            Set("_music", music);
            var ducks = (AudioDuckMix)typeof(ForgeMusicView).GetProperty("Ducks", Fields).GetValue(music);
            void CheckLevels(float gain, float addedLayers)
            {
                // 0.3초 전환이 끝난 뒤의 음량을 본다.
                ducks.Snap();
                typeof(ForgeMusicView).GetMethod("ApplyVolumes", Fields).Invoke(music, null);
                for (int i = 0; i < tracks.Length; i++)
                {
                    float expected = (0.8f - (0.05f * i)) * gain * (i == 0 ? 1 : addedLayers);
                    Assert.AreEqual(expected, tracks[i].volume, 0.001f, $"layer {i}");
                }
            }
            Assert.IsTrue(open.ExecuteAsync(true).GetAwaiter().GetResult());
            var show = typeof(ShopPopupView).GetMethod("ShowPopup", Fields);
            show.Invoke(view, null);
            Assert.IsTrue(popup.activeSelf);
            CheckLevels(0.5f, 0);
            mix.Show(8, true);
            mix.Advance(0.36f);
            typeof(ForgeMusicView).GetMethod("ApplyVolumes", Fields).Invoke(music, null);
            CheckLevels(0.5f, 0.5f);
            music.SetGain(0.6f);
            CheckLevels(0.3f, 0.5f);
            var disable = typeof(ShopPopupView).GetMethod("OnDisable", Fields);
            if (disableFirst)
            {
                disable.Invoke(view, null);
                Assert.AreEqual(ShopState.Closed, _shop.State);
                Assert.IsFalse(_buffs.IsTimerPaused);
                Assert.IsFalse(popup.activeSelf);
                CheckLevels(0.6f, 0.5f);
            }

            // 통신 실패 시에는 요청 잠금이 남은 채로 타이틀로 나올 수 있다.
            using (_status.LockInput())
            {
                leave.Execute();
                Assert.IsFalse(runs.IsPlaying);
                Assert.IsFalse(popup.activeSelf);
                Assert.IsFalse(replace.activeSelf);
                CheckLevels(0.6f, 0.5f);
                Assert.AreEqual(ShopState.Closed, _shop.State);
                Assert.IsTrue(_buffs.IsTimerPaused);
                disable.Invoke(view, null);
            }

            runs.ResumeAsync().GetAwaiter().GetResult();
            Assert.IsFalse(_buffs.IsTimerPaused);
            Assert.IsFalse(_status.IsInputLocked);
            Assert.IsTrue(_storage.Available);
            Assert.IsTrue(_sell.CanSell);
            mix.Advance(0.36f);
            music.SetGain(1);
            CheckLevels(1, 1);
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(open.ExecuteAsync(true).GetAwaiter().GetResult());
                show.Invoke(view, null);
                CheckLevels(0.5f, 1);
                view.Close();
                Assert.IsFalse(popup.activeSelf);
                CheckLevels(1, 1);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private sealed class PurchaseServer : ShopRepository
    {
        public PurchaseServer() : base(null) { }

        public UniTaskCompletionSource<RpcResponseDto<ShopResponseDto>> Reply { get; } = new();
        public int Calls { get; private set; }

        public override UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, int? replace)
        {
            Calls++;
            return Reply.Task;
        }
    }

    // CDX-29. 판정은 고정하고 화면의 실제 구매 진입점, 연출 인계, 닫기와 재진입을 검사한다.
    [TestCase("normal")]
    [TestCase("skipRelic")]
    [TestCase("skipSynergy")]
    [TestCase("closeRelic")]
    [TestCase("closeSynergy")]
    [TestCase("closeCodex")]
    public void ShopScreenCompletionChain(string mode)
    {
        var runs = ResumeWithShop();
        var recovery = new FailedRecovery
        {
            Reply = new RpcResponseDto<RecoveryCheckDto> { Success = true, Result = new RecoveryCheckDto() }
        };
        var flow = new GameFlowManager(recovery, _requests, runs, _runState, _status);
        var server = new PurchaseServer();
        var relics = new RelicManager(_master, null, _status);
        var synergy = new SynergyManager(_master, relics);
        var book = new CodexManager(_master, null, _buffs, _status, null, relics);
        var shop = new ShopManager(server, _master, _status, _currency, relics, synergy, _buffs, book);
        shop.Restore(_shop.Snapshot);
        var slot = shop.Snapshot.Slots[0];
        var open = new OpenShopUseCase(shop);
        var root = new UnityEngine.GameObject("ShopChain");
        var popup = new UnityEngine.GameObject("Shop");
        popup.transform.SetParent(root.transform);
        var stages = new List<string>();
        var relicEnd = new UniTaskCompletionSource();
        var synergyEnd = new UniTaskCompletionSource();
        var bookEnd = new UniTaskCompletionSource();
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var view = root.AddComponent<ShopPopupView>();
            var effects = root.AddComponent<ShopEffectView>();
            var music = root.AddComponent<ForgeMusicView>();
            var message = new UnityEngine.GameObject("Error", typeof(UnityEngine.RectTransform));
            message.transform.SetParent(root.transform);
            void Set(string field, object value) => typeof(ShopPopupView).GetField(field, flags).SetValue(view, value);
            object Call(string name, params object[] args) => typeof(ShopPopupView).GetMethod(name, flags).Invoke(view, args);
            Set("_open", open);
            Set("_lastChance", new CheckLastChanceUseCase(flow));
            Set("_buy", new PurchaseRelicUseCase(shop));
            Set("_popup", popup);
            Set("_effects", effects);
            Set("_music", music);
            Set("_error", message.AddComponent<TMPro.TextMeshProUGUI>());
            Set("_data", new ShopViewData
            {
                Version = 1,
                Cards = new[] { new ShopCard { Slot = slot, Relic = new RelicDto { Grade = "common" } } }
            });
            effects.Acquire = result =>
            {
                Assert.AreEqual(ShopState.Animating, shop.State);
                Assert.IsTrue(shop.Snapshot.Slots[0].IsPurchased);
                CollectionAssert.Contains(relics.GetEquippedIds(), result.RelicId);
                Assert.AreEqual("S01", synergy.Pending.Single().SourceSynergyId);
                Assert.AreEqual(2, book.Unread);
                stages.Add("relic");
                return mode == "skipRelic" ? UniTask.CompletedTask : relicEnd.Task;
            };
            effects.CompleteSynergy = change =>
            {
                stages.Add("synergy");
                return mode == "skipSynergy" ? UniTask.CompletedTask : synergyEnd.Task;
            };
            effects.CompleteCodex = new PlayCodexEventsUseCase(book, item =>
            {
                stages.Add("codex");
                CollectionAssert.AreEquivalent(new[] { "relic", "synergy" }, item.Categories);
                CollectionAssert.AreEquivalent(new[] { slot.RelicId, "S01" }, item.RegisteredIds);
                Assert.AreEqual(mode == "normal" ? 5f : 3f, item.Seconds);
                Assert.AreSame(book.Growth, item.Growth);
                return bookEnd.Task;
            }).ExecuteAsync;
            Assert.IsTrue(shop.SetOpen(true));
            Call("ShowPopup");
            var pending = (UniTask)Call("PurchaseAsync", 1L, slot, null);
            Assert.AreEqual(1, server.Calls);
            Assert.IsEmpty(stages);
            Assert.IsTrue(_status.IsInputLocked);
            server.Reply.TrySetResult(ChainReply(shop.Snapshot, mode == "normal"));
            string[] order = { "relic", "synergy", "codex" };
            var ends = new[] { relicEnd, synergyEnd, bookEnd };
            int closed = -1;
            for (int i = 0; i < order.Length; i++)
            {
                if ((i == 0 && mode == "skipRelic") || (i == 1 && mode == "skipSynergy"))
                {
                    continue;
                }
                CollectionAssert.AreEqual(order.Take(i + 1), stages);
                Assert.AreEqual(UniTaskStatus.Pending, pending.Status);
                Assert.IsTrue(_status.IsInputLocked);
                Assert.IsTrue(_buffs.IsTimerPaused);
                Assert.AreEqual(i == 2, book.Completing);
                // 일반 닫기와 재구매로 진행 중인 연출을 끊지 않는다.
                view.Close();
                Assert.IsTrue(popup.activeSelf);
                ((UniTask)Call("PurchaseAsync", 1L, slot, null)).GetAwaiter().GetResult();
                Assert.AreEqual(1, server.Calls);
                if (mode.Equals("close" + order[i], StringComparison.OrdinalIgnoreCase))
                {
                    closed = i;
                    Call("OnDisable");
                    Assert.IsFalse(popup.activeSelf);
                    Assert.Catch<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
                    Assert.AreEqual(ShopState.Closed, shop.State);
                    Assert.AreEqual(i == 2, _status.IsInputLocked);
                    ends[i].TrySetResult();
                    Assert.IsFalse(_status.IsInputLocked);
                    Assert.IsFalse(_buffs.IsTimerPaused);
                    Assert.IsTrue(shop.SetOpen(true));
                    Call("ShowPopup");
                    break;
                }
                ends[i].TrySetResult();
            }
            if (closed < 0)
            {
                pending.GetAwaiter().GetResult();
            }
            CollectionAssert.AreEqual(order.Take(closed < 0 ? 3 : closed + 1), stages);
            Assert.IsTrue(shop.CanInteract);
            Assert.IsTrue(popup.activeSelf);
            Assert.IsTrue(shop.Snapshot.Slots[0].IsPurchased);
            Assert.IsFalse(_status.IsInputLocked);
            Assert.IsFalse(book.Completing);
            Assert.IsTrue(_buffs.IsTimerPaused);
            Call("OnDisable");
            Assert.IsFalse(_buffs.IsTimerPaused);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void FullBookReplayKeepsLockedOfferAndReturnsToShopOnce()
    {
        ResumeWithShop();
        var server = new PurchaseServer();
        var relics = new RelicManager(_master, null, _status);
        var book = new CodexManager(_master, null, _buffs, _status, null, relics);
        var shop = new ShopManager(server, _master, _status, _currency, relics,
            new SynergyManager(_master, relics), _buffs, book);
        var snapshot = _shop.Snapshot;
        snapshot.Slots[1].IsLocked = true;
        shop.Restore(snapshot);
        Assert.IsTrue(shop.SetOpen(true));
        var stages = new List<string>();
        var finish = new UniTaskCompletionSource();
        var codex = new PlayCodexEventsUseCase(book, presentation =>
        {
            stages.Add("codex");
            Assert.AreEqual(5f, presentation.Seconds);
            return finish.Task;
        });
        UniTask Record(string stage)
        {
            stages.Add(stage);
            return UniTask.CompletedTask;
        }
        var playback = new ShopPurchasePlayback();
        var purchase = shop.PurchaseAsync(1, snapshot.Slots[0], null, result =>
            playback.PlayAsync(result, _ => Record("relic"), _ => Record("synergy"), codex.ExecuteAsync));
        var reply = ChainReply(snapshot, true);
        server.Reply.TrySetResult(reply);
        var replay = codex.ExecuteAsync(reply.Result.CodexEvents);
        Assert.IsFalse(shop.SetOpen(false));
        Assert.IsTrue(book.Completing);
        Assert.IsNull(shop.PurchaseAsync(1, snapshot.Slots[0], null, null).GetAwaiter().GetResult());
        finish.TrySetResult();
        Assert.IsTrue(purchase.GetAwaiter().GetResult().Success);
        replay.GetAwaiter().GetResult();
        CollectionAssert.AreEqual(new[] { "relic", "synergy", "codex" }, stages);
        Assert.AreEqual(1, server.Calls);
        Assert.IsTrue(shop.CanInteract);
        Assert.IsTrue(shop.Snapshot.Slots[1].IsLocked);
        Assert.AreEqual(snapshot.Slots[1].RelicId, shop.Snapshot.Slots[1].RelicId);
        Assert.IsTrue(shop.SetOpen(false));
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    private static RpcResponseDto<ShopResponseDto> ChainReply(ShopStateDto snapshot, bool complete)
    {
        var slots = snapshot.Slots.ToArray();
        string id = slots[0].RelicId;
        slots[0] = new ShopSlotDto { RelicId = id, IsPurchased = true };
        var categories = new[] { "relic", "synergy" };
        return new RpcResponseDto<ShopResponseDto>
        {
            Success = true,
            Result = new ShopResponseDto
            {
                RelicId = id,
                Synergy = JsonSerializer.Deserialize<SynergyChangeDto>(@"{""activated"":[{""synergy_id"":""S01""}]}"),
                CodexEvents = JsonSerializer.SerializeToElement(new[]
                {
                    new CodexEventDto { RegisteredIds = new[] { id }, CompletedCategories = new[] { "relic" } },
                    new CodexEventDto { RegisteredIds = new[] { "S01" }, CompletedCategories = new[] { "synergy" }, IsComplete = complete }
                })
            },
            StateChanges = JsonSerializer.SerializeToElement(new
            {
                shop = new ShopStateDto { ShopVersion = 2, Slots = slots },
                relics = new[] { new UserRelicDto { RelicId = id } },
                synergy_records = Array.Empty<SynergyRecordDto>(),
                synergy = new { pending = new[] { new PendingEffectDto { SourceSynergyId = "S01", RemainingUses = 1 } } },
                codex = new CodexStateDto
                {
                    Growth = new CodexGrowthDto
                    {
                        Target = 55,
                        Registered = complete ? 55 : 54,
                        IsComplete = complete,
                        CompletedCategories = categories
                    },
                    Entries = new[]
                    {
                        new CodexEntryDto { Category = "relic", ContentId = id, Status = "registered", IsNew = true },
                        new CodexEntryDto { Category = "synergy", ContentId = "S01", Status = "registered", IsNew = true }
                    }
                }
            })
        };
    }

    [Test]
    public void ShopCompletionAndReadingPauseOnlyActiveTimeAndBlockOtherActions()
    {
        var changes = Changes(_active, 15, new EquipmentInstanceDto[5]);
        changes["buffs"] = new[]
        {
            new { source_id = "B02", instance_id = Guid.NewGuid(), duration_ms = 30000, remaining_ms = 25000 }
        };
        changes["shop"] = new ShopStateDto
        {
            ShopVersion = 1,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
        };
        var source = new SavedRun { Snapshot = JsonSerializer.SerializeToElement(changes) };
        var runs = new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
        var saves = new TimeSaves();
        var time = new PlayTimeManager(saves, runs, _buffs, _status, new PausableClock(() => _nowMs));
        runs.ResumeAsync().GetAwaiter().GetResult();
        var book = new CodexManager(_master, null, _buffs, _status, null);
        book.Resume(new CodexStateDto
        {
            Entries = Array.Empty<CodexEntryDto>(),
            Growth = new CodexGrowthDto { Target = 55 }
        });

        Assert.IsTrue(_shop.SetOpen(true));
        var animation = new UniTaskCompletionSource();
        var events = new[] { new CodexEventDto { CompletedCategories = new[] { "relic" } } };
        var playing = book.PlayAsync(events, presentation =>
        {
            Assert.AreEqual(3f, presentation.Seconds);
            return animation.Task;
        });
        Assert.IsFalse(_shop.CanInteract);
        Assert.IsFalse(_shop.SetOpen(false));
        _nowMs += 3000;
        animation.TrySetResult();
        playing.GetAwaiter().GetResult();
        Assert.IsTrue(_shop.CanInteract);
        Assert.IsTrue(_buffs.IsTimerPaused);
        _nowMs += 2000;
        time.SaveIfDue();
        Assert.AreEqual(5000, saves.Sent.Single().PlayTime.ElapsedMs);
        Assert.AreEqual(0, saves.Sent.Single().PlayTime.ActiveMs);
        Assert.AreEqual(5000, saves.Sent.Single().BuffTimer.ElapsedMs);
        Assert.IsTrue(_shop.SetOpen(false));

        _nowMs += 1000;
        Assert.IsTrue(book.Open());
        AssertBlocked();
        Assert.IsFalse(_storage.Available);
        Assert.IsFalse(_shop.SetOpen(true));
        _nowMs += 2000;
        time.SetAway(true);
        _nowMs += 10000;
        book.Close();
        Assert.IsTrue(_buffs.IsTimerPaused);
        time.SetAway(false);
        _nowMs += 1000;
        Assert.AreEqual(9000, time.Current.ElapsedMs);
        Assert.AreEqual(2000, time.Current.ActiveMs);
        Assert.AreEqual(7000, _buffs.TimerSample.ElapsedMs);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
        Assert.IsTrue(_storage.Available);
    }

    [Test]
    public void ResumeFinalThenSyncLowerItemWithoutLosingTheStoredHistory()
    {
        Guid lower = Guid.NewGuid();
        var source = new SavedRun();
        var runs = new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
        var slots = new EquipmentInstanceDto[5];
        slots[3] = Item(lower, 15, 3);
        var saved = Changes(_active, 99, slots);
        saved["run"] = new { forge_stage = 7 };
        saved["shop"] = new ShopStateDto
        {
            ShopVersion = 8,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto
            {
                SlotIndex = i,
                RelicId = $"R0{i + 1}",
                IsLocked = i == 1,
                IsPurchased = i == 2
            }).ToArray()
        };
        source.Snapshot = JsonSerializer.SerializeToElement(saved);
        runs.ResumeAsync().GetAwaiter().GetResult();
        Assert.AreEqual("resume", source.Mode);
        AssertFinal();
        Assert.AreEqual(7, _runState.ForgeStage);
        Assert.AreEqual(4, _storage.Slots.EmptyCount);
        Assert.AreEqual(lower, _storage.Slots[3].InstanceId);
        Assert.IsTrue(_shop.Snapshot.Slots[1].IsLocked);
        Assert.IsTrue(_shop.Snapshot.Slots[2].IsPurchased);
        Assert.AreEqual(ShopState.Closed, _shop.State);
        Assert.IsFalse(_buffs.IsTimerPaused);

        slots[3] = Item(_active, 99, 3);
        slots[3].UsedEffects = new List<string> { "R19" };
        var synced = Changes(lower, 15, slots);
        synced["run"] = saved["run"];
        synced["shop"] = saved["shop"];
        source.Snapshot = JsonSerializer.SerializeToElement(synced);
        source.Version++;
        _requests.ReloadState().GetAwaiter().GetResult();
        Assert.AreEqual("sync", source.Mode);
        Assert.AreEqual(source.Version, _version.SaveVersion);
        Assert.IsFalse(_version.TryAdvance("run", source.Version - 1));
        Assert.AreEqual(lower, _storage.Slots.Active.InstanceId);
        Assert.AreEqual(_active, _storage.Slots[3].InstanceId);
        CollectionAssert.AreEqual(new[] { "R19" }, _storage.Slots[3].UsedEffects);
        Assert.IsEmpty(_storage.Slots.BulkCandidates);
        Assert.AreEqual(EnhanceBlock.None, _enhance.Judge(false));
        Assert.AreEqual(EnhanceBlock.Unavailable, _enhance.Judge(true));
        runs.Leave();
        Assert.IsFalse(_storage.Available);
        Assert.IsTrue(_buffs.IsTimerPaused);
    }

    [TestCase("OnPointerUp")]
    [TestCase("OnPointerExit")]
    [TestCase("OnDisable")]
    public void ResumedFinalRequiresFreshHoldAndSendsOnlyOneAttempt(string interrupt)
    {
        var source = new SavedRun
        {
            Snapshot = JsonSerializer.SerializeToElement(Changes(_active, 99, new EquipmentInstanceDto[5]))
        };
        var runs = new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
        var time = new PlayTimeManager(null, runs, _buffs, _status, new PausableClock(() => 0));
        runs.ResumeAsync().GetAwaiter().GetResult();
        AssertFinal();
        var play = new PlayEnhanceEffectUseCase(_enhance, null, _sell, null, null, null);
        var final = new FinalEnhanceUseCase(_enhance, time, runs, play);
        var root = new UnityEngine.GameObject("FinalHoldTest", typeof(UnityEngine.RectTransform));
        try
        {
            // 테스트 어셈블리에서 uGUI를 직접 참조하지 않고 실제 버튼의 한 프레임을 호출한다.
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(HoldButtonView);
            var button = root.AddComponent<HoldButtonView>();
            var fill = type.GetField("_fill", Fields);
            fill.SetValue(button, root.AddComponent(fill.FieldType));
            var elapsed = type.GetField("_elapsed", Fields);
            var update = type.GetMethod("Update", Fields);
            var down = type.GetMethod("OnPointerDown");
            var pointer = Activator.CreateInstance(down.GetParameters()[0].ParameterType, new object[] { null });
            button.Completed += () => final.ExecuteAsync().GetAwaiter().GetResult();

            void At(float seconds)
            {
                elapsed.SetValue(button, seconds - UnityEngine.Time.unscaledDeltaTime);
                update.Invoke(button, null);
            }

            down.Invoke(button, new[] { pointer });
            At(1.49f);
            Assert.IsEmpty(_response.Attempts);
            if (interrupt == "OnDisable")
            {
                type.GetMethod(interrupt, Fields).Invoke(button, null);
            }
            else
            {
                type.GetMethod(interrupt).Invoke(button, new[] { pointer });
            }

            Assert.AreEqual(0f, elapsed.GetValue(button));
            down.Invoke(button, new[] { pointer });
            At(1.49f);
            Assert.IsEmpty(_response.Attempts);
            At(1.5f);
            At(1.6f);
            Assert.AreEqual(1, _response.Attempts.Count);
            Assert.AreNotEqual(Guid.Empty, _response.Attempts[0]);
            Assert.AreEqual(_active, _response.FinalEquipment);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [UnityTest]
    public IEnumerator FinalSendsPlayTimeAndLeavesRunOnlyAfterClear(
        [Values("success", "protected", "destroy")] string outcome)
    {
        return UniTask.ToCoroutine(async () =>
        {
            var source = new SavedRun
            {
                ElapsedMs = 60000,
                Snapshot = JsonSerializer.SerializeToElement(Changes(_active, 99, new EquipmentInstanceDto[5]))
            };
            double nowMs = 0;
            var runs = new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
            var time = new PlayTimeManager(null, runs, _buffs, _status, new PausableClock(() => nowMs));
            await runs.ResumeAsync();
            int left = 0;
            int revealed = 0;
            runs.Left += () => left++;
            var effects = new PlayEquipmentEffectUseCase(_equipment);
            var play = new PlayEnhanceEffectUseCase(
                _enhance, null, _sell, new ShowCurrencyChangesUseCase(new CurrencyManager(_master)), effects, null);
            play.ResultRequested += _ =>
            {
                revealed++;
                Assert.AreEqual(0, left);
            };
            bool isCleared = outcome == "success";
            bool destroyed = outcome == "destroy";
            Guid after = destroyed ? Guid.NewGuid() : _active;
            int level = isCleared ? 100 : 99;
            _response.Final = Success(99, null, Changes(after, destroyed ? 49 : level, new EquipmentInstanceDto[5]));
            _response.Final.RequestId = "confirmed-final";
            var result = _response.Final.Result;
            result.IsFinal = true;
            result.IsCleared = isCleared;
            result.IsDestroyed = destroyed;
            result.InitialResult = isCleared ? "success" : "destroy";
            result.FinalResult = outcome;
            result.LevelAfter = level;
            if (outcome == "protected")
            {
                result.Protection = new EnhanceProtectionDto { Type = "full" };
            }
            if (destroyed)
            {
                result.NewEquipmentId = after;
                result.InheritedLevel = 49;
            }

            int equipmentPlays = 0;
            int handoffs = 0;
            var strike = new UniTaskCompletionSource<bool>();
            int strikes = 0;
            play.StrikeRequested += _ => strikes++;
            play.WaitForFinalStrikeAsync = plan =>
            {
                Assert.AreEqual(1, strikes);
                Assert.AreSame(result, plan.Result);
                return strike.Task;
            };
            var pending = new UniTaskCompletionSource();
            effects.Requested += _ =>
            {
                equipmentPlays++;
                return UniTask.CompletedTask;
            };
            play.BuffRequested += plan =>
            {
                handoffs++;
                Assert.AreSame(result, plan.Result);
                Assert.AreEqual("confirmed-final", plan.RequestId);
                return pending.Task;
            };
            nowMs = 2500;
            var final = new FinalEnhanceUseCase(_enhance, time, runs, play);
            UniTask attempt = final.ExecuteAsync();
            Assert.AreEqual(1, strikes);
            Assert.AreEqual(99, _equipment.Active.CurrentLevel);
            Assert.AreEqual(_active, _equipment.Active.InstanceId);
            Assert.AreEqual(0, revealed);
            Assert.AreEqual(0, handoffs);
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsTrue(_buffs.IsTimerPaused);
            strike.TrySetResult(true);
            await UniTask.WaitUntil(() => handoffs > 0).Timeout(TimeSpan.FromSeconds(5));
            Assert.AreEqual(after, _equipment.Active.InstanceId);
            Assert.AreEqual(destroyed ? 49 : level, _equipment.Active.CurrentLevel);
            Assert.AreEqual(0, left);
            Assert.IsFalse(final.CanExecute);
            Assert.AreEqual(UniTaskStatus.Pending, attempt.Status);
            pending.TrySetResult();
            await attempt;
            Assert.AreEqual(1, handoffs);
            Assert.AreEqual(0, equipmentPlays);
            Assert.AreEqual(1, revealed);
            Assert.AreEqual(62500, _response.PlayTime.ElapsedMs);
            Assert.AreEqual(isCleared ? 1 : 0, left);
            Assert.AreEqual(!isCleared, runs.IsPlaying);
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 최종_타격_중_계정이나_검이_바뀌면_이전_성공으로_회차를_끝내지_않는다(bool account)
    {
        var slots = new EquipmentInstanceDto[5];
        Restore(99, slots);
        _response.Final = Success(99, null, Changes(_active, 100, slots));
        _response.Final.Result.IsFinal = true;
        _response.Final.Result.IsCleared = true;
        var strike = new UniTaskCompletionSource<bool>();
        var play = new PlayEnhanceEffectUseCase(_enhance, null, _sell, null, null, null);
        play.WaitForFinalStrikeAsync = _ => strike.Task;
        int revealed = 0;
        play.ResultRequested += _ => revealed++;
        var attempt = _enhance.EnhanceFinalAsync(Guid.NewGuid(), null, play.StrikeAsync, play.RevealAsync);
        Assert.AreEqual(UniTaskStatus.Pending, attempt.Status);
        Guid current = account ? _active : Guid.NewGuid();
        if (account)
        {
            _buffs.Presentation.BeginAccount();
        }
        _equipment.ApplyStateChanges(JsonSerializer.SerializeToElement(Changes(current, 99, slots)));
        strike.TrySetResult(true);
        Assert.IsNull(attempt.GetAwaiter().GetResult());
        Assert.AreEqual(current, _equipment.Active.InstanceId);
        Assert.AreEqual(99, _equipment.Active.CurrentLevel);
        Assert.AreEqual(0, revealed);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    // 통신이 끊기면 회차에서 먼저 나오고 강화 요청이 나중에 끝난다.
    [TestCase(0)]
    [TestCase(99)]
    public void LateFinalFailureDoesNotReenterChallengeAfterLeaving(int nextLevel)
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        JsonElement Snapshot(int level)
        {
            var changes = Changes(_active, level, new EquipmentInstanceDto[5]);
            changes["enhance"] = new
            {
                combo = 0,
                paused_equipment_id = level == 99 ? _active : (Guid?)null,
                preview = new EnhancePreviewDto
                {
                    EquipmentId = _active,
                    Level = level,
                    IsFinal = level == 99,
                    IsFree = true,
                    IsAffordable = true,
                    Probabilities = new EnhanceRatesDto(),
                    Steps = Array.Empty<EnhanceStepDto>()
                }
            };
            return JsonSerializer.SerializeToElement(changes);
        }
        var source = new SavedRun { Snapshot = Snapshot(99) };
        var runs = new RunManager(source, _version, _master, _requests, _status, _buffs, _enhance, _runState);
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/02_Prefab/GameFlow/FinalChallenge.prefab");
        var root = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var binder = root.GetComponentInChildren<FinalChallengeBinder>(true);
            var view = root.GetComponentInChildren<FinalChallengeView>(true);
            var music = root.AddComponent<ForgeMusicView>();
            var forge = root.AddComponent<ForgeMusicBinder>();
            typeof(ForgeMusicBinder).GetField("_music", Fields).SetValue(forge, music);
            typeof(FinalChallengeBinder).GetField("_music", Fields).SetValue(binder, forge);
            void Check(bool challenge, string step)
            {
                Assert.AreEqual(challenge, view.IsActive, step);
                Assert.AreEqual(challenge ? 0f : 1f, typeof(ForgeMusicView).GetField("_gain", Fields).GetValue(music), step);
            }
            binder.Initialize(new GetEnhanceDisplayUseCase(_enhance), new LeaveRunUseCase(runs), null, () => true, () => { });
            runs.ResumeAsync().GetAwaiter().GetResult();
            Check(true, "resume");
            _response.Pending = new UniTaskCompletionSource<RpcResponseDto<EnhanceResultDto>>();
            var attempt = _enhance.EnhanceFinalAsync(Guid.NewGuid(), null, null, null);
            Assert.IsFalse(view.IsActive);
            runs.Leave();
            Check(false, "leave");
            _response.Pending.TrySetException(new RequestAbandonedException(null));
            Assert.Throws<RequestAbandonedException>(() => attempt.GetAwaiter().GetResult());
            Assert.AreEqual(EnhanceState.TargetReached, _enhance.State);
            Check(false, "late failure");
            source.Snapshot = Snapshot(nextLevel);
            runs.ResumeAsync().GetAwaiter().GetResult();
            Check(nextLevel == 99, "next run");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void AboveTargetResponseDoesNotStoreAgain()
    {
        var items = new EquipmentInstanceDto[5];
        items[1] = Item(Guid.NewGuid(), 15, 1);
        Restore(16, items);
        _response.Response = Success(16, new EnhanceAutoActionDto { Type = "none" }, Changes(_active, 17, items));
        bool stored = false;
        _enhance.EnhanceAsync(null, _ => UniTask.CompletedTask, plan =>
        {
            stored = plan.IsAutoStored;
            return UniTask.CompletedTask;
        }).GetAwaiter().GetResult();
        Assert.IsFalse(stored);
        Assert.AreEqual(17, _equipment.Active.CurrentLevel);
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.AreEqual(4, _storage.Slots.EmptyCount);
        Assert.AreEqual(items[1].InstanceId, _storage.Slots[1].InstanceId);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void EscapeClosesBookBeforeUnderlyingMenu(bool shop)
    {
        ResumeWithShop();
        var book = new CodexManager(_master, null, _buffs, _status, null);
        book.Resume(new CodexStateDto
        {
            Entries = Array.Empty<CodexEntryDto>(),
            Growth = new CodexGrowthDto { Target = 55 }
        });
        var root = new UnityEngine.GameObject("MenuEscape");
        root.SetActive(false);
        try
        {
            void Set(object owner, string key, object value)
            {
                const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
                owner.GetType().GetField(key, Fields).SetValue(owner, value);
            }

            var menus = root.AddComponent<PauseRunBinder>();
            var codex = root.AddComponent<CodexBinder>();
            var view = root.AddComponent<CodexView>();
            var open = new OpenCodexUseCase(book);
            Set(codex, "_open", open);
            Set(view, "_open", open);
            Set(codex, "_book", view);
            Set(menus, "_codex", codex);
            var store = root.AddComponent<ShopBinder>();
            var storage = root.AddComponent<StorageBinder>();
            Set(menus, "_shop", store);
            Set(menus, "_storage", storage);
            if (shop)
            {
                Assert.IsTrue(_shop.SetOpen(true));
                var popup = root.AddComponent<ShopPopupView>();
                var panel = new UnityEngine.GameObject("Shop");
                panel.transform.SetParent(root.transform);
                Set(popup, "_popup", panel);
                Set(popup, "_popupOpen", true);
                Set(popup, "_open", new OpenShopUseCase(_shop));
                Set(popup, "_replace", root.AddComponent<ShopReplaceView>());
                Set(store, "_popup", popup);
                Set(store, "_displayed", new Action<long>(_ => { }));
            }
            else
            {
                var bar = root.AddComponent<StorageSlotBarView>();
                Set(storage, "_bar", bar);
                Set(storage, "_tutorial", new TutorialUseCase(new TutorialManager(_buffs), _status));
                Set(bar, "_slots", Array.Empty<StorageSlotView>());
                Set(bar, "_bulk", new BulkSellUseCase(_sell, _equipment, null));
                Set(bar, "_pause", _storage.Pause());
            }

            Assert.IsTrue(book.Open());
            Assert.IsTrue(menus.TryDismissMenu());
            Assert.IsFalse(book.IsOpen);
            Assert.IsFalse(_status.IsInputLocked);
            Assert.IsTrue(shop ? _shop.CanInteract : storage.BlocksGameplay);
            Assert.IsTrue(_buffs.IsTimerPaused);
            Assert.IsTrue(menus.TryDismissMenu());
            Assert.IsFalse(_buffs.IsTimerPaused);
            Assert.IsFalse(menus.TryDismissMenu());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ReturningTabCancelsActiveSaleWithoutDismissingUnderlyingMenu()
    {
        var runs = CreateWithShop();
        var time = new PlayTimeManager(new TimeSaves(), runs, _buffs, _status, new PausableClock(() => _nowMs));
        runs.ResumeAsync().GetAwaiter().GetResult();
        Restore(50, new EquipmentInstanceDto[5]);
        var choice = new UniTaskCompletionSource<bool>();
        int dismissals = 0;
        bool DismissSale()
        {
            dismissals++;
            return choice.TrySetResult(false);
        }

        var pause = new PauseRunManager(runs, _status, time, () => false);
        var actions = new PauseRunUseCase(pause, DismissSale,
            () => throw new InvalidOperationException(), () => throw new InvalidOperationException());
        var sale = new SellActiveEquipmentUseCase(_sell, _equipment, new PlaySaleEffectUseCase(_sell, null, null));
        var pending = sale.ExecuteAsync(_ => choice.Task);
        Assert.AreEqual(SaleState.AwaitingConfirmation, _sell.State);
        pause.SetAway(true);
        pause.SetAway(true);
        pause.SetAway(false);
        Assert.AreEqual(PauseState.Paused, actions.State);
        Assert.AreEqual(1, dismissals);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.IsFalse(choice.TrySetResult(true));
        actions.Continue();
        Assert.IsTrue(_sell.CanSell);
        Assert.IsFalse(_buffs.IsTimerPaused);
        actions.EndScene();
    }

    [TestCase("swap")]
    [TestCase("sale")]
    [TestCase("drag")]
    [TestCase("shop")]
    public void ReturningTabReleasesUnsentInputButKeepsMenuPause(string kind)
    {
        var runs = CreateWithShop();
        var time = new PlayTimeManager(new TimeSaves(), runs, _buffs, _status, new PausableClock(() => _nowMs));
        runs.ResumeAsync().GetAwaiter().GetResult();
        Restore(15, Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray());
        var pause = new PauseRunManager(runs, _status, time, () => false);
        var actions = new PauseRunUseCase(pause, () => false, () => false, () => false);
        var choice = new UniTaskCompletionSource<bool>();
        using var menu = _storage.Pause();
        using var drag = kind == "drag" ? _storage.LockDragInput() : null;
        int cancellations = 0;
        actions.CancelPendingInput += () =>
        {
            cancellations++;
            drag?.Dispose();
            choice.TrySetResult(false);
        };
        if (kind == "shop")
        {
            Assert.IsTrue(_shop.SetOpen(true));
        }
        var pending = kind switch
        {
            "swap" => _storage.SwapAsync(2, _ => choice.Task, null).AsUniTask(),
            "sale" => _storage.SellAndStoreAsync(2, _ => choice.Task, null).AsUniTask(),
            "shop" => _shop.ApproveAsync(1, () => UniTask.FromResult<bool?>(true), () => choice.Task).AsUniTask(),
            _ => UniTask.CompletedTask
        };
        Assert.IsTrue(_status.IsInputLocked);
        using (_status.LockInput())
        {
            pause.SetAway(true);
            pause.SetAway(true);
            pause.SetAway(false);
            Assert.AreEqual(PauseState.Waiting, actions.State);
        }
        pause.Refresh();
        Assert.AreEqual(1, cancellations);
        Assert.AreEqual(PauseState.Paused, actions.State);
        pending.GetAwaiter().GetResult();
        actions.Continue();
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);
        Assert.AreEqual(0, _exchange.StoreCalls);
        if (kind == "shop")
        {
            Assert.IsTrue(_shop.CanInteract);
            Assert.IsTrue(_shop.SetOpen(false));
        }
        Assert.IsTrue(_storage.Available);
    }

    [Test]
    public void CancelSaleBeforeStoreKeepsAllFiveItemsAndActiveEquipment()
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var confirm = new UniTaskCompletionSource<bool>();
        SalePreview preview = null;
        var pending = _storage.SellAndStoreAsync(2, sale =>
        {
            preview = sale;
            return confirm.Task;
        }, _ => throw new InvalidOperationException());
        AssertBlocked();
        Assert.AreEqual(SaleConfirmLevel.Confirm, preview.ConfirmLevel);
        Assert.AreEqual(items[2].InstanceId, preview.Equipments.Single().InstanceId);
        Assert.IsNull(_storage.SwapAsync(1, null, null).GetAwaiter().GetResult());
        confirm.TrySetResult(false);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        Assert.AreEqual(0, _exchange.StoreCalls);
        CollectionAssert.AreEqual(items.Select(x => x.InstanceId), _storage.Slots.BulkCandidates);
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [Test]
    public void ReopeningWithEmptySlotRejectsStaleSaleBeforeStore()
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        items[4] = null;
        Restore(15, items);
        _exchange.Reject = true;
        var result = _storage.SellAndStoreAsync(2, _ => UniTask.FromResult(true), null);
        Assert.AreEqual(0, _exchange.StoreCalls);
        Assert.IsNull(result.GetAwaiter().GetResult());
        Assert.IsTrue(_storage.Available);
    }

    [Test]
    public void BulkConfirmationRejectsReentryAndCanRetryAfterCancel()
    {
        ResumeWithShop();
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var bulk = new BulkSellUseCase(_sell, _equipment, new PlaySaleEffectUseCase(_sell, null, null));
        var input = new ResolveStorageInputUseCase(_storage);
        foreach (var item in items)
        {
            Assert.IsTrue(bulk.Toggle(item.InstanceId));
        }
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var choice = new UniTaskCompletionSource<bool>();
            var pending = bulk.ExecuteAsync(sale => input.ConfirmStoredSaleAsync(sale, _ => choice.Task));
            Assert.IsFalse(_shop.SetOpen(true));
            Assert.IsNull(bulk.ExecuteAsync(_ => throw new InvalidOperationException()).GetAwaiter().GetResult());
            Assert.IsNull(_storage.SellAndStoreAsync(2, null, null).GetAwaiter().GetResult());
            choice.TrySetResult(false);
            Assert.IsNull(pending.GetAwaiter().GetResult());
            Assert.AreEqual(5, bulk.SelectedIds.Count);
            Assert.IsTrue(_shop.SetOpen(true));
            Assert.IsTrue(_shop.SetOpen(false));
            Assert.IsTrue(_storage.Available);
            Assert.IsFalse(_buffs.IsTimerPaused);
        }
    }

    [Test]
    public void FiveSelectedSalesReconfirmNewBoundEffectAndKeepSelectionAfterRejection()
    {
        ResumeWithShop();
        SetSaleBalance();
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var ids = items.Select(item => item.InstanceId).Reverse().ToArray();
        var bulk = new BulkSellUseCase(_sell, _equipment, new PlaySaleEffectUseCase(_sell, null, null));
        foreach (var id in ids)
        {
            Assert.IsTrue(bulk.Toggle(id));
        }
        var balance = _currency.Balance;
        var slots = _equipment.Storage;
        var choice = new UniTaskCompletionSource<bool>();
        var pending = bulk.ExecuteAsync(sale => _storage.ConfirmStoredSaleAsync(sale, _ => choice.Task));
        _buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            buffs = new[] { new { source_id = "SB04", equipment_instance_id = ids[4], reason = "STORED" } }
        }));
        choice.TrySetResult(true);
        Assert.IsEmpty(_batch.Requests);
        Assert.IsNull(pending.GetAwaiter().GetResult());
        foreach (bool accept in new[] { true, false, true })
        {
            var retry = bulk.ExecuteAsync(sale => _storage.ConfirmStoredSaleAsync(sale, preview =>
            {
                CollectionAssert.AreEqual(new[] { "SB04" }, preview.LostEffectIds);
                Assert.IsTrue(_status.IsInputLocked);
                return UniTask.FromResult(accept);
            })).GetAwaiter().GetResult();
            Assert.AreEqual(accept, retry != null);
            CollectionAssert.AreEqual(ids, bulk.SelectedIds);
            Assert.AreSame(slots, _equipment.Storage);
            Assert.AreSame(balance, _currency.Balance);
            Assert.IsTrue(_storage.Available);
            Assert.IsFalse(_buffs.IsTimerPaused);
        }
        Assert.AreEqual(2, _batch.Requests.Count);
        foreach (var request in _batch.Requests)
        {
            CollectionAssert.AreEqual(ids, request);
        }
    }

    private void SetSaleBalance()
    {
        _currency.ApplySnapshot(new CurrencySnapshotDto
        {
            Gold = 1000,
            Ether = 2,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
    }

    [Test]
    public void FillingLastSlotThenRejectedSaleKeepsFiveItemsForRetry()
    {
        ResumeWithShop();
        SetSaleBalance();
        var items = Enumerable.Range(0, 5).Select(i => i == 4 ? null : Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(50, items);
        Assert.AreEqual(4, _storage.Slots.FirstEmpty);
        var next = Guid.NewGuid();
        items[4] = Item(_active, 50, 4);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(next, 0, items));
        Assert.IsTrue(_storage.StoreAsync(4, _ => UniTask.CompletedTask).GetAwaiter().GetResult().Success);
        Assert.AreEqual(0, _storage.Slots.EmptyCount);
        Assert.IsFalse(_storage.Slots.CanStore);

        // 새 검을 강화한 뒤 방금 채운 칸을 판매 대상으로 선택한다.
        _equipment.ApplySnapshot(new EquipmentSnapshotDto { ActiveEquipment = Item(next, 15), Storage = items.ToList() });
        var slots = _equipment.Storage;
        var balance = _currency.Balance;
        var shop = _shop.Snapshot;
        _exchange.Reject = true;
        var rejected = _storage.SellAndStoreAsync(4, _ => UniTask.FromResult(true), _ => throw new InvalidOperationException());
        Assert.IsFalse(rejected.GetAwaiter().GetResult().Success);
        Assert.AreSame(slots, _equipment.Storage);
        Assert.AreSame(balance, _currency.Balance);
        Assert.AreSame(shop, _shop.Snapshot);
        Assert.AreEqual(next, _equipment.Active.InstanceId);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);

        var choice = new UniTaskCompletionSource<bool>();
        var retry = _storage.SellAndStoreAsync(4, _ => choice.Task, _ => UniTask.CompletedTask);
        using (_status.LockInput())
        {
            choice.TrySetResult(true);
            Assert.IsNull(retry.GetAwaiter().GetResult());
            Assert.IsFalse(_storage.Available);
        }
        Assert.AreEqual(2, _exchange.StoreCalls);
        _exchange.Reject = false;
        items[4] = Item(next, 15, 4);
        var fresh = Guid.NewGuid();
        var changes = Changes(fresh, 0, items);
        changes["currency"] = new { gold = 39405, ether = 10, run_stats = new { }, lifetime_stats = new { } };
        _exchange.Changes = JsonSerializer.SerializeToElement(changes);
        var accepted = _storage.SellAndStoreAsync(4, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask);
        Assert.IsTrue(accepted.GetAwaiter().GetResult().Success);
        Assert.AreEqual(3, _exchange.StoreCalls);
        Assert.AreEqual(_active, _exchange.Sold);
        Assert.AreEqual(fresh, _equipment.Active.InstanceId);
        Assert.AreEqual(next, _storage.Slots[4].InstanceId);
        Assert.AreEqual(39405, _currency.Balance.Gold);
        Assert.AreEqual(10, _currency.Balance.Ether);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    // 판매 후 보관도 판매한 칸에서 보상이 나오고, 상한을 넘은 에테르는 실수령과 소멸량으로 나뉜다.
    [Test]
    public void SaleBeforeStoreShowsSoldSlotAndReceivedReward()
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var sold = items[3].InstanceId;
        var next = Guid.NewGuid();
        items[3] = Item(_active, 15, 3);
        var changes = Changes(next, 0, items);
        changes["currency"] = new { gold = 39405, ether = 999, run_stats = new { }, lifetime_stats = new { } };
        _exchange.Changes = JsonSerializer.SerializeToElement(changes);
        _exchange.StoreResult = new StorageResponseDto
        {
            Action = "sell_and_store",
            StoredEquipmentId = _active,
            SlotIndex = 3,
            NewEquipmentId = next,
            Sale = new SellResponseDto
            {
                SaleType = "stored",
                TotalGold = 38405,
                TotalEther = 1,
                EtherOverflow = 7,
                Sold = new[] { new SoldItemDto { EquipmentId = sold, Gold = 38405, Ether = 8 } }
            }
        };
        SaleSummary shown = null;
        Assert.IsTrue(_storage.SellAndStoreAsync(3, _ => UniTask.FromResult(true), result =>
        {
            shown = _storage.Summary(result);
            return UniTask.CompletedTask;
        }).GetAwaiter().GetResult().Success);
        CollectionAssert.AreEqual(new[] { 3 }, shown.SoldSlots);
        Assert.AreEqual(0, shown.RewardIndex(0, false));
        Assert.AreEqual(0, shown.RewardIndex(0, true));
        Assert.AreEqual(1, shown.Changes[1].Actual);
        Assert.AreEqual(7, shown.Changes[1].Overflow);
        Assert.AreEqual(998, shown.Changes[1].Previous);
        Assert.AreEqual(999, shown.Changes[1].Current);
    }

    // 판매한 칸은 판매 연출 전에 비우고, 연속 거래의 연출은 각자의 칸만 가리킨다.
    [Test]
    public void SaleBeforeStoreClearsSlotBeforeRewardAndNextSwapKeepsOwnSlot()
    {
        var items = PrepareFullSale(3, out var next);
        var order = new List<string>();
        var effect = new PlaySaleEffectUseCase(_sell, new ShowCurrencyChangesUseCase(_currency), null);
        var animation = new UniTaskCompletionSource();
        effect.Requested += sale =>
        {
            order.Add("sale" + sale.SoldSlots.Single());
            return animation.Task;
        };
        UniTask Play(StorageResponseDto result)
        {
            order.Add(result.Action + result.SlotIndex);
            return UniTask.CompletedTask;
        }
        var pending = new SellAndStoreUseCase(_storage, effect).ExecuteAsync(3, _ => UniTask.FromResult(true), Play,
            result =>
            {
                Assert.AreEqual(_active, _storage.Slots[result.SlotIndex].InstanceId);
                order.Add("clear" + result.SlotIndex);
            });
        CollectionAssert.AreEqual(new[] { "clear3", "sale3" }, order);
        Assert.IsNull(_storage.SwapAsync(3, _ => UniTask.FromResult(true), Play).GetAwaiter().GetResult());
        animation.TrySetResult();
        Assert.IsTrue(pending.GetAwaiter().GetResult().Success);

        // 새 검을 강화한 뒤 방금 채운 칸과 바로 교체한다. 판매 연출은 다시 나오지 않는다.
        _equipment.ApplySnapshot(new EquipmentSnapshotDto { ActiveEquipment = Item(next, 1), Storage = items.ToList() });
        items[3] = Item(next, 1, 3);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(_active, 15, items));
        Assert.IsTrue(new SwapEquipmentUseCase(_storage).ExecuteAsync(3, _ => UniTask.FromResult(true), Play)
            .GetAwaiter().GetResult().Success);
        CollectionAssert.AreEqual(new[] { "clear3", "sale3", "sell_and_store3", "swap3" }, order);
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.AreEqual(next, _storage.Slots[3].InstanceId);
    }

    [Test]
    public void SoldSlotStaysEmptyUntilRewardEnds()
    {
        PrepareFullSale(3, out _);
        var root = new UnityEngine.GameObject("SoldSlotTest");
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            StorageSlotView Slot(int index)
            {
                var child = new UnityEngine.GameObject("Slot" + index, typeof(UnityEngine.RectTransform));
                child.transform.SetParent(root.transform);
                var slot = child.AddComponent<StorageSlotView>();
                var highlight = new UnityEngine.GameObject("Highlight");
                highlight.transform.SetParent(child.transform);
                Set(slot, "_highlight", highlight);
                Set(slot, "_label", new UnityEngine.GameObject("Label").AddComponent<TMPro.TextMeshProUGUI>());
                ((TMPro.TMP_Text)slot.GetType().GetField("_label", Fields).GetValue(slot)).transform.SetParent(child.transform);
                return slot;
            }
            var slots = Enumerable.Range(0, 5).Select(Slot).ToArray();
            bool[] Shown() => slots.Select(slot => slot.GetComponentInChildren<TMPro.TMP_Text>().enabled).ToArray();
            var effect = new PlaySaleEffectUseCase(_sell, new ShowCurrencyChangesUseCase(_currency), null);
            var animation = new UniTaskCompletionSource();
            effect.Requested += _ => animation.Task;
            var bar = root.AddComponent<StorageSlotBarView>();
            Set(bar, "_input", new ResolveStorageInputUseCase(_storage));
            Set(bar, "_combined", new SellAndStoreUseCase(_storage, effect));
            Set(bar, "_slots", slots);
            Set(bar, "_selected", 3);
            var pending = (UniTask)typeof(StorageSlotBarView).GetMethod("SellAndStoreAsync", Fields).Invoke(bar, null);
            // 보관 연출이 생략돼도 칸을 다시 보이는지 확인한다.
            bar.enabled = false;
            Assert.AreEqual(1, _exchange.StoreCalls);
            CollectionAssert.AreEqual(new[] { true, true, true, false, true }, Shown());
            animation.TrySetResult();
            pending.GetAwaiter().GetResult();
            CollectionAssert.AreEqual(new[] { true, true, true, true, true }, Shown());
            Assert.IsFalse(bar.BlocksGameplay);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // 확인창 없이 팔리는 낮은 단계 장비로 5칸을 채우고 판매 후 보관 응답을 준비한다.
    private EquipmentInstanceDto[] PrepareFullSale(int slot, out Guid next)
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 10, i)).ToArray();
        foreach (var item in items)
        {
            item.InitialLevel = 10;
        }
        Restore(15, items);
        next = Guid.NewGuid();
        items[slot] = Item(_active, 15, slot);
        var changes = Changes(next, 0, items);
        changes["currency"] = new { gold = 1000, ether = 2, run_stats = new { }, lifetime_stats = new { } };
        _exchange.Changes = JsonSerializer.SerializeToElement(changes);
        return items;
    }

    [TestCase("restore")]
    [TestCase("logout")]
    [TestCase("same")]
    public void StoredSaleAcceptsOnlyTheConfirmedSnapshot(string change)
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        string session = "initial";
        _storage.RequestContext = () => (session, "run");
        var input = new ResolveStorageInputUseCase(_storage);
        var choice = new UniTaskCompletionSource<bool>();
        var pending = input.ConfirmStoredSaleAsync(input.Preview(0), _ => choice.Task);
        if (change == "restore")
        {
            Restore(15, items);
        }
        if (change == "logout")
        {
            session = null;
        }
        choice.TrySetResult(true);
        Assert.AreEqual(change == "same", pending.GetAwaiter().GetResult());
        Assert.IsTrue(input.Available);
    }

    [Test]
    public void MissingConfirmationCannotSendShortcutSwapOrFullSale()
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var input = new ResolveStorageInputUseCase(_storage);
        for (int number = 1; number <= 5; number++)
        {
            Assert.AreEqual(StorageAction.ConfirmSwap, input.Shortcut(number));
            Assert.IsNull(_storage.SwapAsync(number - 1, null, null).GetAwaiter().GetResult());
            Assert.IsNull(_storage.SellAndStoreAsync(number - 1, null, null).GetAwaiter().GetResult());
        }
        Assert.AreEqual(0, _exchange.StoreCalls);
        Assert.IsTrue(input.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase("valid")]
    [TestCase("slot")]
    [TestCase("stored")]
    [TestCase("action")]
    [TestCase("snapshot")]
    [TestCase("missingSale")]
    [TestCase("wrongSale")]
    public void SaleBeforeStoreNotifiesShopOnlyAfterPaymentAndReplacement(string outcome)
    {
        var items = Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray();
        Restore(15, items);
        var sold = items[2].InstanceId;
        var next = Guid.NewGuid();
        items[2] = Item(_active, 15, 2);
        var changes = Changes(next, 0, items);
        changes["currency"] = new { gold = 39405, ether = 8, run_stats = new { }, lifetime_stats = new { } };
        changes["shop"] = new ShopStateDto
        {
            ShopVersion = 2,
            HasNew = true,
            Slots = Enumerable.Range(0, 3).Select(i => new ShopSlotDto { SlotIndex = i, RelicId = $"R0{i + 1}" }).ToArray()
        };
        _exchange.Changes = JsonSerializer.SerializeToElement(changes);
        if (outcome != "valid")
        {
            var balance = _currency.Balance;
            var before = _shop.Snapshot;
            _exchange.StoreResult = new StorageResponseDto
            {
                Action = outcome == "action" ? "swap" : "sell_and_store",
                StoredEquipmentId = outcome == "stored" ? sold : _active,
                SlotIndex = outcome == "slot" ? 5 : 2,
                NewEquipmentId = outcome == "snapshot" ? sold : next,
                Sale = outcome == "missingSale" ? null : new SellResponseDto
                {
                    SaleType = "stored",
                    Sold = new[] { new SoldItemDto { EquipmentId = outcome == "wrongSale" ? _active : sold } }
                }
            };
            int plays = 0;
            var invalid = _storage.SellAndStoreAsync(2, _ => UniTask.FromResult(true), _ =>
            {
                plays++;
                return UniTask.CompletedTask;
            });
            Assert.Throws<JsonException>(() => invalid.GetAwaiter().GetResult());
            Assert.AreEqual(0, plays);
            Assert.AreSame(balance, _currency.Balance);
            Assert.AreSame(before, _shop.Snapshot);
            Assert.AreEqual(_active, _equipment.Active.InstanceId);
            Assert.AreEqual(sold, _storage.Slots[2].InstanceId);
            Assert.IsTrue(_storage.Available);
            Assert.IsFalse(_buffs.IsTimerPaused);
            return;
        }
        int notices = 0;
        _shop.Changed += () =>
        {
            notices++;
            Assert.AreEqual(8, _currency.Balance.Ether);
            Assert.AreEqual(39405, _currency.Balance.Gold);
            Assert.AreEqual(next, _equipment.Active.InstanceId);
            Assert.AreEqual(_active, _storage.Slots[2].InstanceId);
        };
        var animation = new UniTaskCompletionSource();
        var pending = _storage.SellAndStoreAsync(2, _ => UniTask.FromResult(true), _ => animation.Task);
        AssertBlocked();
        Assert.AreEqual(1, notices);
        Assert.AreEqual(sold, _exchange.Sold);
        Assert.AreEqual(_active, _exchange.Stored);
        Assert.IsNull(_storage.SellAndStoreAsync(2, null, null).GetAwaiter().GetResult());
        Assert.IsNull(_storage.StoreAsync(1, null).GetAwaiter().GetResult());
        animation.TrySetResult();
        Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
        Assert.AreEqual(1, _exchange.StoreCalls);
        Assert.IsTrue(_storage.Available);
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void StoreDoesNotApplySaleOrConsumeCurrency(bool accepted)
    {
        Restore(15, new EquipmentInstanceDto[5]);
        _currency.ApplySnapshot(new CurrencySnapshotDto
        {
            Gold = 1000,
            Ether = 2,
            RunStats = new CurrencyRunStatsDto(),
            LifetimeStats = new CurrencyLifetimeStatsDto()
        });
        var before = _currency.Balance;
        var next = Guid.NewGuid();
        var slots = new EquipmentInstanceDto[5];
        slots[3] = Item(_active, 15, 3);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(next, 0, slots));
        _exchange.Reject = !accepted;
        int plays = 0;
        var reply = _storage.StoreAsync(3, result =>
        {
            plays++;
            Assert.AreEqual(3, result.SlotIndex);
            return UniTask.CompletedTask;
        }).GetAwaiter().GetResult();
        Assert.AreEqual(accepted, reply.Success);
        Assert.AreEqual(accepted ? 1 : 0, plays);
        Assert.AreEqual(accepted ? next : _active, _equipment.Active.InstanceId);
        Assert.AreEqual(accepted ? _active : (Guid?)null, _storage.Slots[3]?.InstanceId);
        Assert.AreEqual(1, _exchange.StoreCalls);
        Assert.IsNull(_exchange.Sold);
        Assert.AreSame(before, _currency.Balance);
        Assert.IsTrue(_storage.Available);
    }

    [Test]
    public void StorageAnimationBlocksMovesUntilBothInputLocksAreReleased()
    {
        Restore(15, new EquipmentInstanceDto[5]);
        var slots = new EquipmentInstanceDto[5];
        slots[3] = Item(_active, 15, 3);
        _exchange.Changes = JsonSerializer.SerializeToElement(Changes(Guid.NewGuid(), 0, slots));
        var animation = new UniTaskCompletionSource();
        var pending = _storage.StoreAsync(3, _ => animation.Task);
        var move = new MoveStorageSlotUseCase(_storage);
        RpcResponseDto<StorageResponseDto> Move() => move.ExecuteAsync(3, 1, _ => UniTask.CompletedTask).GetAwaiter().GetResult();
        Assert.IsTrue(_storage.Busy);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsNull(Move());
        Assert.IsNull(_storage.StoreAsync(1, _ => UniTask.CompletedTask).GetAwaiter().GetResult());
        using (_status.LockInput())
        {
            animation.TrySetResult();
            Assert.IsTrue(pending.GetAwaiter().GetResult().Success);
            Assert.IsFalse(_storage.Busy);
            Assert.IsTrue(_status.IsInputLocked);
            Assert.IsNull(Move());
        }
        Assert.AreEqual(0, _exchange.MoveCalls);
        Assert.AreEqual(1, _exchange.StoreCalls);
        _exchange.MoveReply.TrySetResult(new RpcResponseDto<StorageResponseDto> { ErrorCode = RpcErrorCode.InvalidEquipment });
        Assert.IsFalse(Move().Success);
        Assert.AreEqual(1, _exchange.MoveCalls);
        Assert.AreEqual(_active, _storage.Slots[3].InstanceId);
        Assert.IsNull(_storage.Slots[1]);
    }

    [Test]
    public void MoveRequiresLoadedSlotsAndValidSourceAndDestination()
    {
        var move = new MoveStorageSlotUseCase(_storage);
        void Reject(int from, int to) => Assert.IsNull(move.ExecuteAsync(from, to, _ => UniTask.CompletedTask).GetAwaiter().GetResult());
        Reject(0, 2);
        var items = new EquipmentInstanceDto[5];
        items[0] = Item(Guid.NewGuid(), 15, 0);
        items[2] = Item(Guid.NewGuid(), 15, 2);
        Restore(10, items);
        Reject(0, 0);
        Reject(0, 5);
        Reject(-1, 0);
        Reject(4, 2);
        Assert.AreEqual(0, _exchange.MoveCalls);
        Assert.AreEqual(items[0].InstanceId, _storage.Slots[0].InstanceId);
        Assert.IsNull(_storage.Slots[4]);
    }

    [TestCase(false, "accept")]
    [TestCase(true, "accept")]
    [TestCase(true, "reject")]
    [TestCase(false, "reload")]
    [TestCase(true, "cancel")]
    [TestCase(false, "logout")]
    [TestCase(true, "account")]
    [TestCase(true, "next")]
    [TestCase(true, "activeLevel")]
    [TestCase(false, "storedLevel")]
    [TestCase(true, "lostEffect")]
    public void MoveWaitsForServerAndKeepsCombo(bool occupied, string outcome)
    {
        var context = ("session", "run");
        _storage.RequestContext = () => context;
        var items = new EquipmentInstanceDto[5];
        var source = Item(Guid.NewGuid(), 99, 0);
        source.UsedEffects = new List<string> { "R19" };
        var target = occupied ? Item(Guid.NewGuid(), 15, 4) : null;
        items[0] = source;
        items[4] = target;
        Restore(0, items);
        _enhance.ApplyStateChanges(JsonSerializer.SerializeToElement(new { enhance = new { combo = 3, preview = (object)null } }));
        var move = new MoveStorageSlotUseCase(_storage);
        var animation = new UniTaskCompletionSource();
        int plays = 0;
        var pending = move.ExecuteAsync(0, 4, _ =>
        {
            plays++;
            return animation.Task;
        });
        Assert.IsTrue(_storage.Busy);
        Assert.IsTrue(_status.IsInputLocked);
        Assert.IsTrue(_buffs.IsTimerPaused);
        Assert.AreEqual(source.InstanceId, _storage.Slots[0].InstanceId);
        Assert.IsNull(move.ExecuteAsync(0, 4, _ => UniTask.CompletedTask).GetAwaiter().GetResult());
        Assert.AreEqual(1, _exchange.MoveCalls);
        Assert.AreEqual("move_storage_slot", _exchange.MoveRpc);
        var payload = _exchange.MovePayload;
        Assert.AreEqual(4, payload.EnumerateObject().Count());
        Assert.AreEqual(0, payload.GetProperty("from_slot").GetInt32());
        Assert.AreEqual(4, payload.GetProperty("to_slot").GetInt32());
        Assert.AreEqual(source.InstanceId, payload.GetProperty("source_equipment_id").GetGuid());
        Assert.AreEqual(target?.InstanceId, payload.GetProperty("target_equipment_id").Deserialize<Guid?>());
        if (outcome == "reload")
        {
            _equipment.ApplySnapshot(new EquipmentSnapshotDto
            {
                ActiveEquipment = Item(_active, 0),
                Storage = new EquipmentInstanceDto[5].ToList()
            });
        }
        source.SlotIndex = 4;
        if (outcome == "storedLevel")
        {
            source.CurrentLevel = 98;
        }
        if (outcome == "lostEffect")
        {
            source.UsedEffects = new List<string>();
        }
        context = outcome switch
        {
            "logout" => (null, null),
            "account" => ("other", "run"),
            "next" => ("session", "next"),
            _ => context
        };
        if (occupied)
        {
            target.SlotIndex = 0;
        }
        if (outcome == "cancel")
        {
            _exchange.MoveReply.TrySetCanceled();
            Assert.Catch<OperationCanceledException>(() => pending.GetAwaiter().GetResult());
        }
        else
        {
            _exchange.MoveReply.TrySetResult(new RpcResponseDto<StorageResponseDto>
            {
                Success = outcome != "reject",
                Result = new StorageResponseDto { Action = "move", StoredEquipmentId = source.InstanceId, SlotIndex = 4 },
                StateChanges = JsonSerializer.SerializeToElement(new
                {
                    active_equipment = Item(_active, outcome == "activeLevel" ? 1 : 0),
                    storage = new[] { target, null, null, null, source }
                })
            });
            if (outcome == "accept")
            {
                Assert.AreEqual(1, plays);
                Assert.IsTrue(_status.IsInputLocked);
                Assert.AreEqual(source.InstanceId, _storage.Slots[4].InstanceId);
                Assert.AreEqual(target?.InstanceId, _storage.Slots[0]?.InstanceId);
                Assert.AreEqual(0, _storage.Slots[4].StoredOrder);
                animation.TrySetResult();
            }
            if (outcome is "activeLevel" or "storedLevel" or "lostEffect")
            {
                Assert.AreEqual(0, plays);
                Assert.Throws<JsonException>(() => pending.GetAwaiter().GetResult());
                Assert.AreEqual(0, _equipment.Active.CurrentLevel);
                Assert.AreEqual(99, _storage.Slots[0].CurrentLevel);
                CollectionAssert.AreEqual(new[] { "R19" }, _storage.Slots[0].UsedEffects);
            }
            else
            {
                var reply = pending.GetAwaiter().GetResult();
                Assert.AreEqual(outcome is "reload" or "logout" or "account" or "next", reply == null);
            }
        }
        if (outcome != "accept")
        {
            Assert.AreEqual(0, plays);
            Assert.AreEqual(outcome == "reload" ? null : (Guid?)source.InstanceId, _storage.Slots[0]?.InstanceId);
            Assert.AreEqual(target?.InstanceId, _storage.Slots[4]?.InstanceId);
        }
        Assert.AreEqual(_active, _equipment.Active.InstanceId);
        Assert.AreEqual(3, _enhance.GetDisplay().Combo);
        Assert.IsFalse(_status.IsInputLocked);
        Assert.IsFalse(_buffs.IsTimerPaused);
        Assert.IsFalse(_storage.Busy);
    }

    [Test]
    public void CancelledBulkSaleKeepsRackHighlightsAndAcceptsInput()
    {
        Restore(15, Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray());
        var root = new UnityEngine.GameObject("BulkSaleCancelTest");
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            UnityEngine.GameObject Child(string name, UnityEngine.Transform parent, bool active = true)
            {
                var child = new UnityEngine.GameObject(name, typeof(UnityEngine.RectTransform));
                child.SetActive(active);
                child.transform.SetParent(parent);
                return child;
            }
            StorageSlotView Slot(int index)
            {
                var slot = Child("Slot" + index, root.transform).AddComponent<StorageSlotView>();
                var image = slot.gameObject.AddComponent<UnityEngine.UI.Image>();
                Set(slot, "_icon", image);
                Set(slot, "_frame", image);
                Set(slot, "_label", Child("Label", slot.transform).AddComponent<TMPro.TextMeshProUGUI>());
                Set(slot, "_highlight", Child("Highlight", slot.transform, false));
                Set(slot, "_check", Child("Check", slot.transform, false));
                return slot;
            }
            bool[] Shown(StorageSlotView[] views, string child) =>
                views.Select(view => view.transform.Find(child).gameObject.activeSelf).ToArray();

            var closed = Child("Closed", root.transform, false);
            var text = Child("Text", root.transform).AddComponent<TMPro.TextMeshProUGUI>();
            var sale = Child("Sale", closed.transform).AddComponent<SellConfirmPopup>();
            foreach (string key in new[] { "_equipmentText", "_rewardText", "_lostEffectText", "_questionText" })
            {
                Set(sale, key, text);
            }
            var slots = Enumerable.Range(0, 5).Select(Slot).ToArray();
            var full = Child("Full", root.transform, false).AddComponent<StorageFullPopup>();
            var bulk = new BulkSellUseCase(_sell, _equipment, new PlaySaleEffectUseCase(_sell, null, null));
            var bar = root.AddComponent<StorageSlotBarView>();
            Set(bar, "_input", new ResolveStorageInputUseCase(_storage));
            Set(bar, "_bulk", bulk);
            Set(bar, "_slots", slots);
            Set(bar, "_full", full);
            Set(bar, "_detail", Child("Detail", root.transform, false).AddComponent<StorageDetailPopup>());
            Set(bar, "_salePopup", sale);
            Set(bar, "_sprite", (Func<string, UnityEngine.Sprite>)(_ => null));
            object Call(string name, params object[] args) => typeof(StorageSlotBarView).GetMethod(name, Fields).Invoke(bar, args);

            Call("Select", 1);
            Call("Select", 3);
            var expected = new[] { false, true, false, true, false };
            CollectionAssert.AreEqual(expected, Shown(slots, "Highlight"));

            // 닫힌 부모 아래의 확인창은 열리는 즉시 취소로 응답한다.
            ((UniTask)Call("SellAsync")).GetAwaiter().GetResult();
            Assert.AreEqual(2, bulk.SelectedIds.Count);
            CollectionAssert.AreEqual(expected, Shown(slots, "Highlight"));
            CollectionAssert.AreEqual(new bool[5], Shown(slots, "Check"));
            Assert.IsFalse(bar.BlocksGameplay);
            Assert.IsFalse(_status.IsInputLocked);
            Call("Select", 3);
            CollectionAssert.AreEqual(new[] { false, true, false, false, false }, Shown(slots, "Highlight"));

            Set(full, "_slots", slots);
            var button = Child("Button", root.transform).AddComponent<UnityEngine.UI.Button>();
            Set(full, "_swap", button);
            Set(full, "_sellAndStore", button);
            full.Render(_storage.View, 4, null, _ => null);
            CollectionAssert.AreEqual(new[] { false, false, false, false, true }, Shown(slots, "Check"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void SwapPressDoesNotCarryOverUnlockOrReopenedConfirmation()
    {
        var root = new UnityEngine.GameObject("SwapPressTest", typeof(UnityEngine.UI.Image));
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            UnityEngine.UI.Button Button(object owner, string key)
            {
                var button = new UnityEngine.GameObject(key).AddComponent<UnityEngine.UI.Button>();
                button.transform.SetParent(root.transform);
                owner.GetType().GetField(key, Fields).SetValue(owner, button);
                return button;
            }
            var data = new UnityEngine.EventSystems.PointerEventData(null);
            // 입력 모듈은 누를 때마다 클릭 가능 표시를 켠 뒤 처리기를 부른다.
            bool Press(UnityEngine.UI.Button button)
            {
                data.eligibleForClick = true;
                button.GetComponent<StoragePressGuard>().OnPointerDown(data);
                return data.eligibleForClick;
            }

            bool ready = false;
            var full = root.AddComponent<StorageFullPopup>();
            var buttons = new[] { Button(full, "_swap"), Button(full, "_sellAndStore") };
            Button(full, "_cancel");
            full.Initialize(_ => { }, () => { }, () => { }, () => { }, () => ready);
            foreach (var button in buttons)
            {
                ready = false;
                Assert.IsFalse(Press(button));
                // 놓기 전에 잠금이 풀려도 누를 때의 상태를 따른다.
                ready = true;
                Assert.IsFalse(data.eligibleForClick);
                Assert.IsTrue(Press(button));
                button.interactable = false;
                Assert.IsFalse(Press(button));
            }

            var popup = root.AddComponent<StorageSwapConfirmPopup>();
            var accept = Button(popup, "_accept");
            Button(popup, "_cancel");
            popup.Initialize();
            Assert.IsTrue(Press(accept));
            typeof(StoragePressGuard).GetMethod("OnDisable", Fields).Invoke(accept.GetComponent<StoragePressGuard>(), null);
            Assert.IsFalse(data.eligibleForClick, "닫힌 확인창의 누름은 다음 확인창으로 이어지지 않는다.");
            Assert.IsTrue(Press(accept));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase("_storeButton")]
    [TestCase("_sell")]
    public void ImmediateRequestIgnoresLockedPressAndRunsOnceAfterNewPress(string key)
    {
        // 확인창 없이 바로 보관하는 빈칸 1개와 바로 판매하는 낮은 단계 장비를 쓴다.
        var items = Enumerable.Range(0, 5).Select(i => i == 4 ? null : Item(Guid.NewGuid(), 10, i)).ToArray();
        items[0].InitialLevel = 10;
        Restore(15, items);
        _exchange.Reject = true;
        _batch.ActiveReply.TrySetResult(new RpcResponseDto<SellResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
        var root = new UnityEngine.GameObject("ImmediatePressTest");
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string name, object value) => owner.GetType().GetField(name, Fields).SetValue(owner, value);
            T Child<T>(string name) where T : UnityEngine.Component
            {
                var child = new UnityEngine.GameObject(name);
                child.transform.SetParent(root.transform);
                return child.AddComponent<T>();
            }
            void Buttons(object owner, params string[] names)
            {
                foreach (string name in names)
                {
                    Set(owner, name, Child<UnityEngine.UI.Button>(name));
                }
            }

            var bar = root.AddComponent<StorageSlotBarView>();
            var detail = Child<StorageDetailPopup>("Detail");
            var full = Child<StorageFullPopup>("Full");
            var swap = Child<StorageSwapConfirmPopup>("Swap");
            Buttons(bar, "_storeButton", "_detailButton");
            Buttons(detail, "_selectAll", "_sell", "_swap", "_close");
            Buttons(full, "_swap", "_sellAndStore", "_cancel");
            Buttons(swap, "_accept", "_cancel");
            Set(detail, "_slots", Array.Empty<StorageSlotView>());
            Set(bar, "_slots", Array.Empty<StorageSlotView>());
            Set(bar, "_detail", detail);
            Set(bar, "_full", full);
            Set(bar, "_swapPopup", swap);
            var play = new PlaySaleEffectUseCase(_sell, null, null);
            bar.Initialize(new ResolveStorageInputUseCase(_storage), new StoreEquipmentUseCase(_storage),
                new SwapEquipmentUseCase(_storage), new MoveStorageSlotUseCase(_storage), new SellAndStoreUseCase(_storage, null),
                new SellStoredEquipmentUseCase(_sell, _equipment, play), new BulkSellUseCase(_sell, _equipment, play),
                _ => null, () => 0);
            Set(bar, "_selected", 0);

            bool store = key == "_storeButton";
            object target = store ? bar : detail;
            var button = (UnityEngine.UI.Button)target.GetType().GetField(key, Fields).GetValue(target);
            var data = new UnityEngine.EventSystems.PointerEventData(null);
            int Calls() => store ? _exchange.StoreCalls : _batch.ActiveCalls;
            void Press()
            {
                data.eligibleForClick = true;
                button.GetComponent<StoragePressGuard>().OnPointerDown(data);
            }
            // 입력 모듈처럼 클릭할 수 있는 누름만 버튼에 전달한다.
            void Release()
            {
                if (data.eligibleForClick)
                {
                    button.onClick.Invoke();
                }
            }

            using (_status.LockInput())
            {
                Press();
            }
            Release();
            Assert.AreEqual(0, Calls());

            Press();
            Release();
            Assert.AreEqual(1, Calls());
            Assert.IsFalse(bar.BlocksGameplay);
            Assert.IsFalse(_status.IsInputLocked);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ReleasedPressDoesNotCancelAnotherButtonWhenClosed()
    {
        var root = new UnityEngine.GameObject("ReleasedPressTest");
        try
        {
            StoragePressGuard Guard(string name)
            {
                var button = new UnityEngine.GameObject(name).AddComponent<UnityEngine.UI.Button>();
                button.transform.SetParent(root.transform);
                typeof(StoragePressGuard).GetMethod("Bind", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { button, null });
                return button.GetComponent<StoragePressGuard>();
            }
            // 입력 모듈은 포인터마다 같은 데이터를 다시 쓴다.
            var data = new UnityEngine.EventSystems.PointerEventData(null);
            void Press(StoragePressGuard guard)
            {
                data.eligibleForClick = true;
                guard.OnPointerDown(data);
            }
            void Close(StoragePressGuard guard) => typeof(StoragePressGuard)
                .GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guard, null);

            var first = Guard("First");
            var second = Guard("Second");
            Press(first);
            first.OnPointerUp(data);
            Assert.IsTrue(data.eligibleForClick, "정상 클릭은 취소하지 않는다.");
            Press(second);
            Close(first);
            Assert.IsTrue(data.eligibleForClick, "먼저 놓은 버튼이 닫혀도 새 누름은 유지한다.");
            Close(second);
            Assert.IsFalse(data.eligibleForClick, "누르고 있는 버튼이 닫히면 취소한다.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void CancelledFullSaleKeepsSelectionAndReplacesOldRejection()
    {
        Restore(15, Enumerable.Range(0, 5).Select(i => Item(Guid.NewGuid(), 50, i)).ToArray());
        var root = new UnityEngine.GameObject("FullSaleCancelTest");
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            UnityEngine.GameObject Child(string name)
            {
                var child = new UnityEngine.GameObject(name, typeof(UnityEngine.RectTransform));
                child.transform.SetParent(root.transform);
                return child;
            }
            var bar = root.AddComponent<StorageSlotBarView>();
            var full = Child("Full").AddComponent<StorageFullPopup>();
            var surface = new UnityEngine.GameObject("Surface", typeof(UnityEngine.RectTransform));
            surface.transform.SetParent(full.transform);
            var notice = Child("Notice").AddComponent<TMPro.TextMeshProUGUI>();
            var text = Child("Text").AddComponent<TMPro.TextMeshProUGUI>();
            var sale = Child("Sale").AddComponent<SellConfirmPopup>();
            foreach (string key in new[] { "_equipmentText", "_rewardText", "_lostEffectText", "_questionText" })
            {
                Set(sale, key, text);
            }
            Set(bar, "_input", new ResolveStorageInputUseCase(_storage));
            Set(bar, "_combined", new SellAndStoreUseCase(_storage, null));
            Set(bar, "_full", full);
            Set(bar, "_salePopup", sale);
            Set(bar, "_notice", notice);
            Set(bar, "_selected", 4);
            object Call(string name, params object[] args) => typeof(StorageSlotBarView).GetMethod(name, Fields).Invoke(bar, args);
            object Get(string name) => typeof(StorageSlotBarView).GetField(name, Fields).GetValue(bar);

            ((UniTask)Call("ExecuteAsync", StorageAction.ShowUnavailable, 4)).GetAwaiter().GetResult();
            Assert.AreEqual(notice.text, Get("_message"));

            // 부모가 꺼져 있어 확인창은 열리는 즉시 취소로 응답한다.
            ((UniTask)Call("SellAndStoreAsync")).GetAwaiter().GetResult();
            Assert.AreEqual(0, _exchange.StoreCalls);
            Assert.AreEqual(4, Get("_selected"));
            Assert.IsNull(Get("_message"));
            Assert.AreEqual("교체하거나 판매할 장비를 선택하세요.", notice.text);
            Assert.IsTrue(surface.GetComponent<UnityEngine.CanvasGroup>().blocksRaycasts);
            Assert.IsFalse(bar.BlocksGameplay);
            Assert.IsFalse(_status.IsInputLocked);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RejectedSlotDropRestoresImageAndReleasesOnlyDragLock(bool occupied)
    {
        var items = new EquipmentInstanceDto[5];
        items[0] = Item(Guid.NewGuid(), 15, 0);
        items[4] = occupied ? Item(Guid.NewGuid(), 50, 4) : null;
        Restore(0, items);
        var root = new UnityEngine.GameObject("SlotDropTest", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        try
        {
            var bar = root.AddComponent<StorageSlotBarView>();
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string name, object value) => typeof(StorageSlotBarView).GetField(name, Fields).SetValue(bar, value);
            Set("_input", new ResolveStorageInputUseCase(_storage));
            Set("_move", new MoveStorageSlotUseCase(_storage));
            Set("_full", root.AddComponent<StorageFullPopup>());
            Set("_detail", root.AddComponent<StorageDetailPopup>());
            Set("_slots", Array.Empty<StorageSlotView>());
            Set("_notice", root.AddComponent<TMPro.TextMeshProUGUI>());
            int restored = 0;
            Assert.IsTrue(bar.BeginDrag(DragPoint.StorageSlot, 0, () => restored++));
            var pending = bar.DropAsync(DragPoint.StorageSlot, 0, DragPoint.StorageSlot, 4);
            Assert.AreEqual(1, _exchange.MoveCalls);
            Assert.IsTrue(_status.IsInputLocked);
            _exchange.MoveReply.TrySetResult(new RpcResponseDto<StorageResponseDto>
            {
                ErrorCode = RpcErrorCode.InvalidEquipment,
                Message = "장비가 변경되었습니다."
            });
            Assert.IsFalse(pending.GetAwaiter().GetResult());
            Assert.IsTrue(_status.IsInputLocked);
            Assert.AreEqual(0, restored);
            using (_status.LockInput())
            {
                bar.EndDrag();
                Assert.IsTrue(_status.IsInputLocked);
            }
            Assert.AreEqual(1, restored);
            Assert.AreEqual(items[0].InstanceId, _storage.Slots[0].InstanceId);
            Assert.AreEqual(items[4]?.InstanceId, _storage.Slots[4]?.InstanceId);
            Assert.IsFalse(_status.IsInputLocked);
            Assert.IsFalse(_buffs.IsTimerPaused);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PressDuringSlotDropCannotClickOrMoveImageAfterReply(bool accepted)
    {
        var source = Item(Guid.NewGuid(), 15, 0);
        Restore(15, new[] { source, null, null, null, null });
        var root = new UnityEngine.GameObject("SlotRepressTest", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            var input = new ResolveStorageInputUseCase(_storage);
            var bar = root.AddComponent<StorageSlotBarView>();
            Set(bar, "_input", input);
            Set(bar, "_move", new MoveStorageSlotUseCase(_storage));
            Set(bar, "_bulk", new BulkSellUseCase(_sell, _equipment, null));
            Set(bar, "_slots", new StorageSlotView[5]);
            input.Changed += () => typeof(StorageSlotBarView).GetMethod("ResetView", Fields).Invoke(bar, null);
            var image = root.AddComponent<UnityEngine.CanvasGroup>();
            var drag = root.AddComponent<StorageDragController>();
            var target = new UnityEngine.GameObject("Target", typeof(UnityEngine.RectTransform));
            // GetComponentInParent는 비활성 부모를 건너뛰므로 도착 슬롯은 활성 상태로 따로 둔다.
            var end = target.AddComponent<StorageDragController>();
            Set(drag, "_bar", bar);
            Set(drag, "_image", image);
            Set(drag, "_point", DragPoint.StorageSlot);
            Set(end, "_bar", bar);
            Set(end, "_point", DragPoint.StorageSlot);
            Set(end, "_slot", 4);
            try
            {
                var type = typeof(StorageDragController);
                var pointerType = type.GetMethod("OnDrag").GetParameters()[0].ParameterType;
                var pointer = Activator.CreateInstance(pointerType, new object[] { null });
                void Send(string name) => type.GetMethod(name).Invoke(drag, new[] { pointer });
                void Move(float x) => pointerType.GetProperty("position").SetValue(pointer, new UnityEngine.Vector2(x, 0));
                var click = pointerType.GetProperty("eligibleForClick");
                var hit = pointerType.GetProperty("pointerCurrentRaycast");
                object raycast = Activator.CreateInstance(hit.PropertyType);
                hit.PropertyType.GetProperty("gameObject").SetValue(raycast, target);

                Move(30);
                Send("OnInitializePotentialDrag");
                Send("OnDrag");
                hit.SetValue(pointer, raycast);
                Send("OnEndDrag");
                Assert.AreEqual(1, _exchange.MoveCalls);

                var dropped = image.transform.position;
                click.SetValue(pointer, true);
                Send("OnInitializePotentialDrag");
                Assert.AreEqual(false, click.GetValue(pointer), "응답 대기 중 누른 슬롯은 해제 뒤 클릭되지 않는다.");
                Move(90);
                Send("OnDrag");
                Assert.AreEqual(dropped, image.transform.position);

                source.SlotIndex = 4;
                _exchange.MoveReply.TrySetResult(new RpcResponseDto<StorageResponseDto>
                {
                    Success = accepted,
                    Result = new StorageResponseDto { Action = "move", StoredEquipmentId = source.InstanceId, SlotIndex = 4 },
                    StateChanges = JsonSerializer.SerializeToElement(new
                    {
                        active_equipment = Item(_active, 15),
                        storage = new[] { null, null, null, null, source }
                    })
                });
                Assert.IsFalse(bar.BlocksGameplay);
                Assert.IsFalse(_status.IsInputLocked);
                Assert.AreEqual(UnityEngine.Vector3.zero, image.transform.position);
                Send("OnDrag");
                Assert.IsFalse(bar.BlocksGameplay, "대기 중 누른 입력으로 다시 끌 수 없다.");
                click.SetValue(pointer, true);
                Send("OnInitializePotentialDrag");
                Assert.AreEqual(true, click.GetValue(pointer), "잠금 해제 뒤 새로 누르면 클릭할 수 있다.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void BlockedRackClearsHighlightAndKeysDoNotOpenOverOtherPopup()
    {
        Restore(15, new EquipmentInstanceDto[5]);
        var root = new UnityEngine.GameObject("RackFocusTest");
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            var bar = root.AddComponent<StorageSlotBarView>();
            var slot = root.AddComponent<StorageSlotView>();
            var highlight = new UnityEngine.GameObject("Highlight");
            highlight.transform.SetParent(root.transform);
            Set(slot, "_highlight", highlight);
            Set(bar, "_input", new ResolveStorageInputUseCase(_storage));
            Set(bar, "_bulk", new BulkSellUseCase(_sell, _equipment, null));
            Set(bar, "_slots", new[] { slot });
            var keys = typeof(StorageSlotBarView).GetField("_shortcuts", Fields);
            keys.SetValue(bar, Array.CreateInstance(keys.FieldType.GetElementType(), 0));
            bool AcceptsKey() => (bool)typeof(StorageSlotBarView).GetProperty("AcceptsKey", Fields).GetValue(bar);

            bool open = false;
            Assert.IsTrue(AcceptsKey());
            typeof(StorageSlotBarView).GetProperty("IsOtherPopupOpen", Fields).SetValue(bar, (Func<bool>)(() => open));
            Assert.IsTrue(AcceptsKey());
            open = true;
            Assert.IsFalse(AcceptsKey());
            Set(bar, "_pause", _storage.Pause());
            Assert.IsTrue(AcceptsKey(), "이미 연 보관함 창은 계속 조작한다.");

            Assert.IsTrue(highlight.activeSelf);
            typeof(StorageSlotBarView).GetMethod("OnDisable", Fields).Invoke(bar, null);
            Assert.IsFalse(highlight.activeSelf);
            Assert.IsFalse(_buffs.IsTimerPaused);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RestoreCancelsDragWithoutWaitingForPointerUp(bool cancelFirst)
    {
        Restore(15, new EquipmentInstanceDto[5]);
        var root = new UnityEngine.GameObject("StorageRestoreTest", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var bar = root.AddComponent<StorageSlotBarView>();
            var drag = root.AddComponent<StorageDragController>();
            var image = root.AddComponent<UnityEngine.CanvasGroup>();
            var full = root.AddComponent<StorageFullPopup>();
            var input = new ResolveStorageInputUseCase(_storage);
            void Set(object owner, string key, object value)
            {
                owner.GetType().GetField(key, Fields).SetValue(owner, value);
            }

            var button = root.AddComponent(typeof(StorageFullPopup).GetField("_swap", Fields).FieldType);
            Set(full, "_swap", button);
            Set(full, "_sellAndStore", button);
            Set(bar, "_full", full);
            Set(bar, "_detail", root.AddComponent<StorageDetailPopup>());
            Set(bar, "_swapPopup", root.AddComponent<StorageSwapConfirmPopup>());
            Set(bar, "_bulk", new BulkSellUseCase(_sell, _equipment, null));
            Set(bar, "_notice", root.AddComponent(Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro", true)));
            Set(bar, "_input", input);
            Set(bar, "_slots", Array.Empty<StorageSlotView>());
            Set(drag, "_bar", bar);
            Set(drag, "_image", image);
            Set(drag, "_point", DragPoint.ActiveEquipment);
            var reset = typeof(StorageSlotBarView).GetMethod("ResetView", Fields);
            input.Changed += () => reset.Invoke(bar, null);

            var move = typeof(StorageDragController).GetMethod("OnDrag");
            var pointerType = move.GetParameters()[0].ParameterType;
            var pointer = Activator.CreateInstance(pointerType, new object[] { null });
            pointerType.GetProperty("position").SetValue(pointer, new UnityEngine.Vector2(30, 40));
            var press = typeof(StorageDragController).GetMethod("OnInitializePotentialDrag");
            var click = pointerType.GetProperty("eligibleForClick");
            var buttonType = pointerType.GetProperty("button");
            void Button(string name) => buttonType.SetValue(pointer, Enum.Parse(buttonType.PropertyType, name));
            using (input.LockDragInput())
            {
                click.SetValue(pointer, true);
                press.Invoke(drag, new[] { pointer });
                Assert.AreEqual(true, click.GetValue(pointer), "활성 장비의 축복 건너뛰기 클릭을 보존한다.");
                Set(drag, "_point", DragPoint.StorageSlot);
                press.Invoke(drag, new[] { pointer });
                Assert.AreEqual(false, click.GetValue(pointer));
                Set(drag, "_point", DragPoint.ActiveEquipment);
            }
            move.Invoke(drag, new[] { pointer });
            Assert.IsFalse(bar.BlocksGameplay, "잠금 중 누른 입력은 해제 후 재생하지 않는다.");

            Button("Right");
            press.Invoke(drag, new[] { pointer });
            move.Invoke(drag, new[] { pointer });
            Assert.IsFalse(bar.BlocksGameplay);
            Button("Left");
            press.Invoke(drag, new[] { pointer });
            Restore(15, new EquipmentInstanceDto[5]);
            move.Invoke(drag, new[] { pointer });
            Assert.IsFalse(bar.BlocksGameplay, "복원 전 누른 입력으로 새 장비를 끌 수 없다.");

            press.Invoke(drag, new[] { pointer });
            move.Invoke(drag, new[] { pointer });
            Assert.IsTrue(bar.BlocksGameplay);
            typeof(StorageSlotBarView).GetMethod("ClickSlot", Fields).Invoke(bar, new object[] { 0 });
            typeof(StorageSlotBarView).GetMethod("Toggle", Fields).Invoke(bar, null);
            Assert.IsTrue(bar.BlocksGameplay);
            AssertBlocked();
            Assert.IsFalse(image.blocksRaycasts);
            Button("Middle");
            typeof(StorageDragController).GetMethod("OnEndDrag").Invoke(drag, new[] { pointer });
            Assert.IsFalse(image.blocksRaycasts, "같은 포인터의 다른 버튼으로 드롭하지 않는다.");
            Button("Left");
            Assert.IsFalse(bar.BeginDrag(DragPoint.ActiveEquipment, -1, null));
            if (cancelFirst)
            {
                Assert.IsFalse(bar.DropAsync(DragPoint.ActiveEquipment, -1, DragPoint.Invalid, -1).GetAwaiter().GetResult());
                AssertBlocked();
                bar.EndDrag();
                Assert.IsFalse(_status.IsInputLocked);
                Assert.AreEqual(_active, _equipment.Active.InstanceId);
                Assert.AreEqual(5, _storage.Slots.EmptyCount);
            }

            using (_buffs.PauseTimer())
            {
                Restore(16, new EquipmentInstanceDto[5]);
                Assert.IsFalse(_status.IsInputLocked);
                Assert.IsTrue(_buffs.IsTimerPaused);
                Assert.IsTrue(image.blocksRaycasts);
                Assert.AreEqual(1f, image.alpha);
                Assert.AreEqual(UnityEngine.Vector3.zero, image.transform.position);
                move.Invoke(drag, new[] { pointer });
                Assert.IsFalse(bar.BlocksGameplay);
            }

            Assert.IsFalse(_buffs.IsTimerPaused);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void DragReturnsToSlotAfterResizeAndFocusLoss()
    {
        Restore(15, new[] { Item(Guid.NewGuid(), 15, 0), null, null, null, null });
        var root = new UnityEngine.GameObject("ResizeDragTest", typeof(UnityEngine.RectTransform));
        root.SetActive(false);
        try
        {
            const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(object owner, string key, object value) => owner.GetType().GetField(key, Fields).SetValue(owner, value);
            var bar = root.AddComponent<StorageSlotBarView>();
            Set(bar, "_input", new ResolveStorageInputUseCase(_storage));
            var slot = new UnityEngine.GameObject("Slot", typeof(UnityEngine.RectTransform));
            slot.transform.SetParent(root.transform, false);
            slot.transform.localPosition = new UnityEngine.Vector3(100, 0);
            var image = new UnityEngine.GameObject("Item", typeof(UnityEngine.RectTransform)).AddComponent<UnityEngine.CanvasGroup>();
            image.transform.SetParent(slot.transform, false);
            var home = new UnityEngine.Vector3(0, 22);
            image.transform.localPosition = home;
            var drag = slot.AddComponent<StorageDragController>();
            Set(drag, "_bar", bar);
            Set(drag, "_image", image);
            Set(drag, "_point", DragPoint.StorageSlot);
            var data = new UnityEngine.EventSystems.PointerEventData(null);

            foreach (float scale in new[] { 0.5f, 2f })
            {
                data.position = data.pressPosition;
                drag.OnInitializePotentialDrag(data);
                data.position = data.pressPosition + new UnityEngine.Vector2(40, 60);
                drag.OnDrag(data);
                Assert.IsTrue(_status.IsInputLocked);
                Assert.AreNotEqual(home, image.transform.localPosition);

                // 화면 크기가 바뀌면 캔버스의 위치와 배율이 달라진다. 뒤이어 포커스를 잃는다.
                root.transform.position = new UnityEngine.Vector3(300 * scale, 200 * scale);
                root.transform.localScale = UnityEngine.Vector3.one * scale;
                typeof(StorageSlotBarView).GetMethod("CancelPendingInput", Fields).Invoke(bar, null);

                Assert.AreEqual(home, image.transform.localPosition);
                Assert.IsTrue(image.blocksRaycasts);
                Assert.IsFalse(bar.BlocksGameplay);
                Assert.IsFalse(_status.IsInputLocked);
                Assert.IsFalse(_buffs.IsTimerPaused);
                drag.OnDrag(data);
                Assert.IsFalse(bar.BlocksGameplay, "복귀 뒤 이전 누름으로 다시 끌지 않는다.");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // 서버가 상태와 함께 보낸 귀속 버프의 종료를 반영한 뒤 한 번만 알린다.
    [TestCase("sell")]
    [TestCase("store")]
    [TestCase("swap")]
    public void ReleasedBuffsAreReportedOnceAfterStateIsApplied(string action)
    {
        Guid stored = Guid.NewGuid();
        Guid next = action == "swap" ? stored : Guid.NewGuid();
        var items = new EquipmentInstanceDto[5];
        items[2] = action == "swap" ? Item(stored, 50, 2) : null;
        Restore(50, items);
        var moved = new EquipmentInstanceDto[5];
        moved[2] = action == "sell" ? null : Item(_active, 50, 2);
        var changes = Changes(next, 0, moved);
        changes["currency"] = new { gold = 1000, ether = 0, run_stats = new { }, lifetime_stats = new { } };
        _exchange.Changes = JsonSerializer.SerializeToElement(changes);
        var ending = new BuffEventDto { Type = "end", BuffId = "B07", Level = 5 };
        _exchange.BuffEvents = new[] { ending };
        var reports = new List<BuffEventDto>();
        _buffs.Released += events =>
        {
            Assert.AreEqual(next, _equipment.Active.InstanceId);
            reports.AddRange(events);
        };

        if (action == "sell")
        {
            _batch.ActiveReply.TrySetResult(new RpcResponseDto<SellResponseDto>
            {
                Success = true,
                StateChanges = _exchange.Changes,
                Result = new SellResponseDto { Sold = Array.Empty<SoldItemDto>(), BuffEvents = _exchange.BuffEvents }
            });
            _sell.SellAsync(_equipment.Active, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask).GetAwaiter().GetResult();
        }
        else
        {
            var task = action == "swap"
                ? _storage.SwapAsync(2, _ => UniTask.FromResult(true), _ => UniTask.CompletedTask)
                : _storage.StoreAsync(2, _ => UniTask.CompletedTask);
            Assert.IsTrue(task.GetAwaiter().GetResult().Success);
        }

        CollectionAssert.AreEqual(new[] { ending }, reports);
        _buffs.NotifyReleased(null);
        _buffs.NotifyReleased(Array.Empty<BuffEventDto>());
        Assert.AreEqual(1, reports.Count);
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

        public List<Guid> Attempts { get; } = new();
        public Guid FinalEquipment { get; private set; }
        public PlayTimeDto PlayTime { get; private set; }
        public RpcResponseDto<EnhanceResultDto> Final { get; set; }
        public UniTaskCompletionSource<RpcResponseDto<EnhanceResultDto>> Pending { get; set; }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
            Guid equipmentId, Guid attemptId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
        {
            Attempts.Add(attemptId);
            FinalEquipment = equipmentId;
            PlayTime = playTime;
            if (Pending != null)
            {
                return Pending.Task;
            }
            // 거절 응답으로 게이트를 다시 열어 버튼 자체가 중복 호출을 막는지 본다.
            return UniTask.FromResult(Final ?? new RpcResponseDto<EnhanceResultDto> { ErrorCode = RpcErrorCode.VersionConflict });
        }

        public override UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
            Guid equipmentId, BuffTimerSampleDto buffTimer, PlayTimeDto playTime)
        {
            return UniTask.FromResult(Response);
        }
    }

    private class TimeSaves : PlayStateRepository
    {
        public TimeSaves() : base(null)
        {
        }

        public List<PlayStateDto> Sent { get; } = new();

        public override UniTask<bool> SaveAsync(PlayStateDto state)
        {
            Sent.Add(state);
            return UniTask.FromResult(true);
        }
    }

    private class SavedRun : RunRepository
    {
        public SavedRun() : base(null)
        {
        }

        public string Mode { get; private set; }
        public long Version { get; set; } = 8;
        public long ElapsedMs { get; set; }
        public JsonElement Snapshot { get; set; }

        public override UniTask<RpcResponseDto<RunEntryDto>> LoadAsync(string mode, string executionId)
        {
            Mode = mode;
            return UniTask.FromResult(new RpcResponseDto<RunEntryDto>
            {
                Success = true,
                SaveVersion = Version,
                Result = new RunEntryDto
                {
                    Run = new RunSummaryDto
                    {
                        RunId = "run",
                        Status = "in_progress",
                        BalanceVersionId = "test",
                        ElapsedMs = ElapsedMs
                    }
                },
                StateChanges = Snapshot
            });
        }
    }

    [TestCase(0)]
    [TestCase(50)]
    public void TabAndActiveSaleRespectFirstInputBeforeNextUpdate(int level)
    {
        Restore(level, new EquipmentInstanceDto[5]);
        var storage = new ResolveStorageInputUseCase(_storage);
        var sale = new SellActiveEquipmentUseCase(_sell, _equipment, new PlaySaleEffectUseCase(_sell, null, null));
        IDisposable menu = null;
        sale.IsStorageBlocked = () => menu != null;
        bool OpenTab()
        {
            if (!storage.Available)
            {
                return false;
            }
            menu = storage.Pause();
            return true;
        }
        int prompts = 0;
        var choice = new UniTaskCompletionSource<bool>();
        UniTask<bool> Confirm(SalePreview preview)
        {
            prompts++;
            return choice.Task;
        }

        // Tab과 F 사이에 공용 입력 바인더의 Update가 아직 실행되지 않았다.
        Assert.IsTrue(OpenTab());
        var blocked = sale.ExecuteAsync(Confirm);
        Assert.AreEqual(0, _batch.ActiveCalls);
        Assert.AreEqual(0, prompts);
        Assert.IsNull(blocked.GetAwaiter().GetResult());
        menu.Dispose();
        menu = null;

        var first = sale.ExecuteAsync(Confirm);
        if (level == 50)
        {
            Assert.AreEqual(1, prompts);
            Assert.IsFalse(OpenTab());
            Assert.AreEqual(SaleState.AwaitingConfirmation, _sell.State);
            Assert.IsTrue(_buffs.IsTimerPaused);
            choice.TrySetResult(false);
            Assert.IsNull(first.GetAwaiter().GetResult());
            Assert.AreEqual(0, _batch.ActiveCalls);
            choice = new UniTaskCompletionSource<bool>();
            first = sale.ExecuteAsync(Confirm);
            choice.TrySetResult(true);
        }
        Assert.AreEqual(1, _batch.ActiveCalls);
        Assert.IsFalse(OpenTab());
        _batch.ActiveReply.TrySetResult(new RpcResponseDto<SellResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
        Assert.IsFalse(first.GetAwaiter().GetResult().Success);
        Assert.IsTrue(OpenTab());
        menu.Dispose();
        Assert.IsFalse(_buffs.IsTimerPaused);
    }

    private sealed class BatchSale : SellRepository
    {
        public BatchSale() : base(null) { }

        public int ActiveCalls { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<SellResponseDto>> ActiveReply { get; } = new();

        public override UniTask<RpcResponseDto<SellResponseDto>> SellAsync(Guid equipmentId)
        {
            ActiveCalls++;
            return ActiveReply.Task;
        }

        public List<Guid[]> Requests { get; } = new();

        public override UniTask<RpcResponseDto<SellResponseDto>> SellBatchAsync(IReadOnlyList<Guid> equipmentIds)
        {
            Requests.Add(equipmentIds.ToArray());
            return UniTask.FromResult(new RpcResponseDto<SellResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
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
        public int StoreCalls { get; private set; }
        public int SwapCalls { get; private set; }
        public int MoveCalls { get; private set; }
        public string MoveRpc { get; private set; }
        public JsonElement MovePayload { get; private set; }
        public UniTaskCompletionSource<RpcResponseDto<StorageResponseDto>> MoveReply { get; } = new();

        protected override UniTask<RpcResponseDto<StorageResponseDto>> SendMoveAsync(string rpc, object payload)
        {
            MoveCalls++;
            MoveRpc = rpc;
            MovePayload = JsonSerializer.SerializeToElement(payload);
            return MoveReply.Task;
        }
        public Guid Stored { get; private set; }
        public StorageResponseDto StoreResult { get; set; }
        public BuffEventDto[] BuffEvents { get; set; }
        public Guid? Sold { get; private set; }
        public bool Reject { get; set; }

        public override UniTask<RpcResponseDto<StorageResponseDto>> StoreAsync(Guid active, int slot, Guid? sell)
        {
            StoreCalls++;
            Stored = active;
            Sold = sell;
            if (Reject)
            {
                return UniTask.FromResult(new RpcResponseDto<StorageResponseDto> { ErrorCode = RpcErrorCode.VersionConflict });
            }
            _enhance.ApplyStateChanges(Changes);
            return UniTask.FromResult(new RpcResponseDto<StorageResponseDto>
            {
                Success = true,
                StateChanges = Changes,
                Result = StoreResult ?? new StorageResponseDto
                {
                    Action = sell.HasValue ? "sell_and_store" : "store",
                    SlotIndex = slot,
                    StoredEquipmentId = active,
                    BuffEvents = BuffEvents,
                    Sale = sell.HasValue ? new SellResponseDto
                    {
                        SaleType = "stored",
                        Sold = new[] { new SoldItemDto { EquipmentId = sell.Value } }
                    } : null,
                    NewEquipmentId = Changes.GetProperty("active_equipment").GetProperty("instance_id").GetGuid()
                }
            });
        }

        public override UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
        {
            SwapCalls++;
            // 공통 요청 관리자가 보관함 응답을 넘기는 순서를 재현한다.
            _enhance.ApplyStateChanges(Changes);
            return UniTask.FromResult(new RpcResponseDto<StorageResponseDto>
            {
                Success = true,
                StateChanges = Changes,
                Result = new StorageResponseDto
                {
                    Action = "swap",
                    SlotIndex = slot,
                    BuffEvents = BuffEvents,
                    StoredEquipmentId = Changes.GetProperty("storage")[slot].GetProperty("instance_id").GetGuid()
                }
            });
        }
    }
}
