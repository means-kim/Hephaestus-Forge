using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

public class StorageTests
{
    [TestCase(0, 1, "1  +1")]
    [TestCase(4, 99, "5  +99")]
    public void RackLabelKeepsNumberAndLevelWhilePopupsKeepName(int index, int level, string label)
    {
        var equipment = new EquipmentManager(EquipmentTestData.CreateMasterData());
        var item = equipment.GetDisplay(Item(index, level));
        Assert.AreEqual(label, StorageSlotView.SlotLabel(index, item, true));
        Assert.AreEqual($"{label}\n{item.Name}", StorageSlotView.SlotLabel(index, item, false));
        Assert.AreEqual($"{index + 1}  빈칸", StorageSlotView.SlotLabel(index, null, true));
    }

    [Test]
    public void CapacityWarningTracksLastSlotAndMissingArtDoesNotStartMotion()
    {
        var root = new UnityEngine.GameObject("Storage effects");
        try
        {
            var warning = new UnityEngine.GameObject("Capacity");
            warning.transform.SetParent(root.transform);
            var effects = root.AddComponent<StorageEffectView>();
            const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(StorageEffectView).GetField("_fullWarning", Fields).SetValue(effects, warning);
            effects.ShowCapacity(1);
            Assert.IsFalse(warning.activeSelf);
            effects.ShowCapacity(0);
            Assert.IsTrue(warning.activeSelf);
            effects.PlayAsync(null, null, true, 0.3f, default).GetAwaiter().GetResult();
            effects.Stop();
            Assert.IsTrue(warning.activeSelf);
            effects.ShowCapacity(1);
            Assert.IsFalse(warning.activeSelf);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private sealed class DelayedSwapRepository : StorageRepository
    {
        public DelayedSwapRepository() : base(null) { }

        public readonly UniTaskCompletionSource<RpcResponseDto<StorageResponseDto>> Reply = new();
        public int Calls { get; private set; }

        public override UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(Guid target, int slot)
        {
            Calls++;
            return Reply.Task;
        }
    }

    [TestCase("cancel")]
    [TestCase("reload")]
    [TestCase("afterSend")]
    [TestCase("logout")]
    [TestCase("switchAfterSend")]
    [TestCase("request")]
    [TestCase("B04")]
    [TestCase("B07")]
    public void SwapStopsWhenConfirmationIsNoLongerValid(string reason)
    {
        var rows = new List<BalanceRuleDto>
        {
            Rule("storage_config", "{\"slot_count\":5}"),
            Rule("equipment_config", "{\"appearance_interval\":5}"),
            Rule("equipment_definitions", "{\"appearance_index\":0}"),
            Rule("equipment_grades", "{\"grade\":\"common\",\"min_level\":0}")
        };
        var master = new MasterDataManager(null, null, null);
        var rules = new BalanceRuleSet("0.1.0", rows);
        typeof(MasterDataManager).GetProperty(nameof(MasterDataManager.Rules)).SetValue(master, rules);
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var equipment = new EquipmentManager(master);
        var shop = new ShopManager(null, master, status, null, null, null, buffs);
        var sell = new SellManager(null, master, status, null, equipment, null, buffs, shop, null);
        var repository = new DelayedSwapRepository();
        var manager = new StorageManager(repository, master, equipment, buffs, sell, shop, null, null, null, status);
        var swap = new SwapEquipmentUseCase(manager);
        string session = "current";
        manager.RequestContext = () => (session, "run");
        var target = new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), SlotIndex = 2, StoredOrder = 0, CurrentLevel = 2 };
        var snapshot = new EquipmentSnapshotDto
        {
            ActiveEquipment = new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = 3 },
            Storage = new List<EquipmentInstanceDto> { null, null, target, null, null }
        };
        equipment.ApplySnapshot(snapshot);
        var choice = new UniTaskCompletionSource<bool>();
        int confirmations = 0;
        int animations = 0;
        UniTask<bool> Confirm(StorageViewModel view)
        {
            confirmations++;
            Assert.AreEqual(target.InstanceId, view.Items[2].InstanceId);
            return choice.Task;
        }

        UniTask Play(StorageResponseDto result)
        {
            animations++;
            return UniTask.CompletedTask;
        }

        var pending = swap.ExecuteAsync(2, Confirm, Play);
        Assert.IsTrue(manager.Busy);
        Assert.IsTrue(status.IsInputLocked);
        Assert.IsFalse(sell.CanSell);
        Assert.IsTrue(buffs.IsTimerPaused);
        Assert.IsNull(swap.ExecuteAsync(2, Confirm, Play).GetAwaiter().GetResult());
        Assert.AreEqual(1, confirmations);
        if (reason == "reload")
        {
            target.InstanceId = Guid.NewGuid();
            equipment.ApplySnapshot(snapshot);
        }

        bool effectsChanged = reason == "B04" || reason == "B07";
        if (effectsChanged)
        {
            var effect = new BuffStateDto
            {
                SourceId = reason,
                EquipmentInstanceId = snapshot.ActiveEquipment.InstanceId
            };
            buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new { buffs = new[] { effect } }));
            CollectionAssert.AreEqual(new[] { reason }, manager.View.LostEffects);
        }

        bool otherRequest = reason == "request";
        if (otherRequest)
        {
            status.Begin();
        }

        if (reason == "logout")
        {
            session = null;
        }
        choice.TrySetResult(reason != "cancel");
        bool sent = reason is "afterSend" or "switchAfterSend";
        Assert.AreEqual(sent ? 1 : 0, repository.Calls);
        if (sent)
        {
            Assert.IsTrue(status.IsInputLocked);
            Assert.IsFalse(sell.CanSell);
            Assert.IsNull(swap.ExecuteAsync(2, Confirm, Play).GetAwaiter().GetResult());
            Assert.AreEqual(1, confirmations);
            Assert.AreEqual(1, repository.Calls);
            var previous = JsonSerializer.SerializeToElement(snapshot);
            if (reason == "switchAfterSend")
            {
                session = "other";
            }
            else
            {
                snapshot.ActiveEquipment.InstanceId = Guid.NewGuid();
                equipment.ApplySnapshot(snapshot);
            }
            using (status.LockInput())
            {
                repository.Reply.TrySetResult(new RpcResponseDto<StorageResponseDto>
                {
                    Success = true,
                    StateChanges = previous
                });
                Assert.IsFalse(manager.Busy);
                Assert.IsTrue(status.IsInputLocked);
            }
        }
        var response = pending.GetAwaiter().GetResult();
        if (effectsChanged)
        {
            Assert.AreEqual(RpcErrorCode.VersionConflict, response.ErrorCode);
            Assert.IsFalse(response.Success);
            CollectionAssert.AreEqual(new[] { reason }, manager.View.LostEffects);
        }
        else
        {
            Assert.IsNull(response);
        }
        Assert.IsFalse(manager.Busy);
        Assert.AreEqual(otherRequest, status.IsInputLocked);
        Assert.AreEqual(otherRequest, buffs.IsTimerPaused);
        Assert.AreEqual(0, animations);
        Assert.AreEqual(target.InstanceId, equipment.Storage[2].InstanceId);
        Assert.AreEqual(snapshot.ActiveEquipment.InstanceId, equipment.Active.InstanceId);
        if (otherRequest)
        {
            status.End();
        }

        Assert.IsTrue(manager.Available);
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    private static BalanceRuleDto Rule(string key, string json)
    {
        return new BalanceRuleDto
        {
            SystemType = "equipment",
            ContentId = key,
            RuleData = JsonSerializer.Deserialize<JsonElement>(json)
        };
    }

    [Test]
    public void ReadsStorageRuleFromMigration()
    {
        string path = Path.Combine(UnityEngine.Application.dataPath, "../supabase/migrations/20261222213100_storage_core.sql");
        string sql = File.ReadAllText(path);
        int start = sql.IndexOf('{');
        int end = sql.IndexOf('}', start);
        var config = JsonSerializer.Deserialize<StorageConfigDto>(sql.Substring(start, end - start + 1));
        Assert.AreEqual(5, config.SlotCount);
        Assert.AreEqual(0.2f, config.StoreDuration);
        Assert.AreEqual(0.3f, config.SwapDuration);
        Assert.AreEqual(0.15f, config.DragReturnDuration);
        Assert.AreEqual(8, config.DragThresholdPx);
        Assert.IsTrue(config.IsPlaceholder);
    }

    [Test]
    public void ClosingStorageDoesNotResumeOtherPauses()
    {
        var status = new RequestStatusManager();
        var buffs = new BuffManager(status, new BuffTimer(() => 0));
        var manager = new StorageManager(null, null, null, buffs, null, null, null, null, null, status);
        var input = new ResolveStorageInputUseCase(manager);
        using (input.Pause())
        {
            Assert.IsTrue(buffs.IsTimerPaused);
            status.Begin();
        }

        Assert.IsTrue(buffs.IsTimerPaused);
        status.End();
        Assert.IsFalse(buffs.IsTimerPaused);
    }

    [TestCase(0, 0, false)]
    [TestCase(10, 10, false)]
    [TestCase(10, 9, false)]
    [TestCase(10, 11, true)]
    [TestCase(0, 99, true)]
    [TestCase(0, 100, false)]
    public void Eligibility(int initial, int level, bool expected)
    {
        var slots = new StorageSlots(Item(null, level, initial), new EquipmentInstance[5], 5);
        Assert.AreEqual(expected, slots.CanStore);
        Assert.AreEqual(expected ? StorageAction.Store : StorageAction.ShowUnavailable, StoreButtonPolicy.Shortcut(slots, 1));
    }

    [TestCase(0, StorageAction.EnterSlotSelection)]
    [TestCase(3, StorageAction.EnterSlotSelection)]
    [TestCase(4, StorageAction.Store)]
    [TestCase(5, StorageAction.OpenFullManagement)]
    public void StoreButton(int used, StorageAction expected)
    {
        var items = Enumerable.Range(0, 5).Select(i => i < used ? Item(i) : null).ToArray();
        var slots = new StorageSlots(Item(null), items, 5);
        Assert.AreEqual(expected, StoreButtonPolicy.Resolve(slots));
        Assert.AreEqual(used == 5 ? (int?)null : used, slots.FirstEmpty);
    }

    [Test]
    public void DragStartsOnlyFromEligibleEquipmentOrOccupiedSlot()
    {
        var slots = Sample();
        Assert.IsTrue(DragDropResolver.CanStart(slots, DragPoint.ActiveEquipment, -1));
        Assert.IsTrue(DragDropResolver.CanStart(slots, DragPoint.StorageSlot, 0));
        Assert.IsTrue(DragDropResolver.CanStart(slots, DragPoint.StorageSlot, 4));
        Assert.IsFalse(DragDropResolver.CanStart(slots, DragPoint.StorageSlot, 1));
        Assert.IsFalse(DragDropResolver.CanStart(slots, DragPoint.StorageSlot, -1));
        Assert.IsFalse(DragDropResolver.CanStart(slots, DragPoint.StorageSlot, 5));
        Assert.IsFalse(DragDropResolver.CanStart(slots, DragPoint.Invalid, 0));
        Assert.IsFalse(DragDropResolver.CanStart(slots, DragPoint.Anvil, 0));
        var empty = new StorageSlots(null, new EquipmentInstance[5], 5);
        Assert.IsFalse(DragDropResolver.CanStart(empty, DragPoint.ActiveEquipment, -1));
    }

    [Test]
    public void SelectAllPreservesGapsAndSeparateCopiesOfTheSameEquipment()
    {
        var items = new[] { Item(0, 15), null, Item(2, 15), Item(3, 99), null };
        var slots = new StorageSlots(Item(null), items, 5);
        CollectionAssert.AreEqual(new[] { items[0].InstanceId, items[2].InstanceId }, slots.BulkCandidates);
        var empty = new StorageSlots(slots.Active, new EquipmentInstance[5], 5);
        CollectionAssert.IsEmpty(empty.BulkCandidates);
        Assert.AreEqual(5, empty.EmptyCount);
    }

    [Test]
    public void RestoresGapsAndExcludesFinalChallengeFromBatch()
    {
        StorageSlots slots = Sample();
        Assert.AreEqual(1, slots.FirstEmpty);
        Assert.AreEqual(StorageAction.ConfirmSwap, StoreButtonPolicy.Shortcut(slots, 1));
        Assert.AreEqual(StorageAction.Store, StoreButtonPolicy.Shortcut(slots, 2));
        Assert.AreEqual(StorageAction.ConfirmSwap, StoreButtonPolicy.Shortcut(slots, 5));
        Assert.AreEqual(StorageAction.None, StoreButtonPolicy.Shortcut(slots, 6));
        CollectionAssert.AreEqual(new[] { slots[0].InstanceId }, slots.BulkCandidates);
    }

    [TestCase(DragPoint.ActiveEquipment, -1, DragPoint.StorageSlot, 1, StorageAction.Store)]
    [TestCase(DragPoint.ActiveEquipment, -1, DragPoint.StorageSlot, 4, StorageAction.ConfirmSwap)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.Anvil, -1, StorageAction.ConfirmSwap)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.StorageSlot, 1, StorageAction.MoveSlot)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.StorageSlot, 0, StorageAction.MoveSlot)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.StorageSlot, 4, StorageAction.ReturnToOrigin)]
    [TestCase(DragPoint.StorageSlot, 1, DragPoint.Anvil, -1, StorageAction.ReturnToOrigin)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.StorageSlot, 5, StorageAction.ReturnToOrigin)]
    [TestCase(DragPoint.StorageSlot, 4, DragPoint.Invalid, -1, StorageAction.ReturnToOrigin)]
    [TestCase(DragPoint.ActiveEquipment, 0, DragPoint.Invalid, -1, StorageAction.ReturnToOrigin)]
    public void Drop(DragPoint start, int from, DragPoint end, int to, StorageAction expected)
    {
        Assert.AreEqual(expected, DragDropResolver.Resolve(Sample(), start, from, end, to));
    }

    [TestCase(DragPoint.StorageSlot, 4, new[] { 0, 1, 2, 3 })]
    [TestCase(DragPoint.StorageSlot, 0, new[] { 1, 2, 3, 4 })]
    [TestCase(DragPoint.StorageSlot, 1, new int[0])]
    [TestCase(DragPoint.ActiveEquipment, -1, new[] { 0, 1, 2, 3, 4 })]
    public void DragHighlightsOnlyReachableSlots(DragPoint start, int from, int[] expected)
    {
        StorageSlots slots = Sample();
        CollectionAssert.AreEqual(expected, Enumerable.Range(0, 5).Where(i => DragDropResolver.CanDrop(slots, start, from, i)));
    }

    [Test]
    public void RestoreAndReplaySwapPreserveGapsAndEquipmentHistory()
    {
        var equipment = new EquipmentManager(null);
        Guid active = Guid.NewGuid();
        Guid final = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        var remaining = new { instance_id = other, current_level = 20, slot_index = 3, stored_order = 8 };
        var stored = new
        {
            instance_id = final,
            current_level = 99,
            highest_level = 99,
            slot_index = 1,
            stored_order = 4,
            used_effects = new[] { "R19" },
            special_attempt_history = new[] { 10, 20 }
        };
        var restored = JsonSerializer.SerializeToElement(new
        {
            active_equipment = new { instance_id = active, current_level = 12 },
            storage = new object[] { null, stored, null, remaining, null }
        });
        equipment.ApplyStateChanges(restored);
        var slots = new StorageSlots(equipment.Active, equipment.Storage, 5);
        Assert.AreEqual(0, slots.FirstEmpty);
        Assert.AreEqual(3, slots.EmptyCount);
        Assert.AreEqual(4, slots[1].StoredOrder);
        CollectionAssert.AreEqual(new[] { other }, slots.BulkCandidates);
        Assert.AreEqual(StorageAction.ConfirmSwap, StoreButtonPolicy.Shortcut(slots, 2));

        var swapped = JsonSerializer.SerializeToElement(new
        {
            active_equipment = new
            {
                instance_id = final,
                current_level = 99,
                highest_level = 99,
                used_effects = stored.used_effects,
                special_attempt_history = stored.special_attempt_history
            },
            storage = new object[]
            {
                null, new { instance_id = active, current_level = 12, slot_index = 1, stored_order = 9 },
                null, remaining, null
            }
        });
        // 같은 확정 응답을 다시 받아도 클라이언트가 두 위치를 재교환하면 안 된다.
        for (int i = 0; i < 2; i++)
        {
            equipment.ApplyStateChanges(swapped);
            var current = new StorageSlots(equipment.Active, equipment.Storage, 5);
            Assert.AreEqual(final, current.Active.InstanceId);
            Assert.AreEqual(99, current.Active.CurrentLevel);
            CollectionAssert.AreEqual(slots[1].UsedEffects, current.Active.UsedEffects);
            CollectionAssert.AreEqual(new[] { "R19" }, current.Active.UsedEffects);
            CollectionAssert.AreEqual(new[] { 10, 20 }, current.Active.SpecialAttemptHistory);
            Assert.AreEqual(active, current[1].InstanceId);
            Assert.AreEqual(9, current[1].StoredOrder);
            Assert.AreEqual(other, current[3].InstanceId);
            Assert.AreEqual(8, current[3].StoredOrder);
            Assert.IsNull(current[0]);
            Assert.IsNull(current[2]);
            Assert.IsNull(current[4]);
        }

        equipment.ApplyStateChanges(JsonSerializer.SerializeToElement(new
        {
            active_equipment = new { instance_id = Guid.NewGuid(), current_level = 0 },
            storage = new object[5]
        }));
        var nextRun = new StorageSlots(equipment.Active, equipment.Storage, 5);
        Assert.AreEqual(5, nextRun.EmptyCount);
        Assert.IsFalse(nextRun.CanStore);
        Assert.IsEmpty(nextRun.BulkCandidates);
    }

    [Test]
    public void RejectMissingIdsAndStoredMetadataOnActiveEquipment()
    {
        var empty = new EquipmentInstance[5];
        Assert.Throws<ArgumentException>(() => new StorageSlots(Item(null, id: Guid.Empty), empty, 5));
        Assert.Throws<ArgumentException>(() => new StorageSlots(Item(0), empty, 5));
        Assert.Throws<ArgumentException>(() => new StorageSlots(Item(null, order: 0), empty, 5));
        empty[0] = Item(0, id: Guid.Empty);
        Assert.Throws<ArgumentException>(() => new StorageSlots(Item(null), empty, 5));
    }

    [Test]
    public void InvalidSnapshotsAreRejected()
    {
        var active = Item(null);
        var items = new EquipmentInstance[5];
        items[1] = Item(0);
        Assert.Throws<ArgumentException>(() => new StorageSlots(active, items, 5));
        items[1] = Item(1, id: active.InstanceId);
        Assert.Throws<ArgumentException>(() => new StorageSlots(active, items, 5));
        items[1] = Item(1);
        items[3] = Item(3, order: 1);
        Assert.Throws<ArgumentException>(() => new StorageSlots(active, items, 5));
    }

    [Test]
    public void OnlyLeavingBoundEffectsAreShown()
    {
        StorageSlots slots = Sample();
        var effects = new[] { "B04", "B07", "SB04", "B02" }
            .Select(id => new BuffStateDto { SourceId = id, EquipmentInstanceId = slots.Active.InstanceId })
            .Append(new BuffStateDto { SourceId = "B04", EquipmentInstanceId = slots[0].InstanceId });
        var view = new StorageViewModel(slots, _ => null, effects);
        CollectionAssert.AreEqual(new[] { "B04", "B07" }, view.LostEffects);
        Assert.IsTrue(view.MatchesEffects(effects.Reverse()));
        Assert.IsTrue(view.MatchesEffects(effects.Take(2)));
        Assert.IsFalse(view.MatchesEffects(effects.Take(1)));
        Assert.IsFalse(view.MatchesEffects(Array.Empty<BuffStateDto>()));
    }

    [Test]
    public void StoredGuaranteeInvalidatesOnlyTheConfirmedSale()
    {
        StorageSlots slots = Sample();
        var buffs = new BuffManager(new RequestStatusManager(), new BuffTimer(() => 0));
        var active = new BuffStateDto { SourceId = "B04", EquipmentInstanceId = slots.Active.InstanceId };
        var guarantee = new BuffStateDto
        {
            SourceId = "SB04",
            EquipmentInstanceId = slots[0].InstanceId,
            Reason = "STORED"
        };

        string[] Bound(int slot) => buffs.GetBoundEffects(slots[slot].InstanceId).Select(item => item.SourceId).ToArray();

        buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new { buffs = new[] { active } }));
        var before = new StorageViewModel(slots, _ => null, buffs.Buffs, Bound(0));
        buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new { buffs = new[] { active, guarantee } }));
        CollectionAssert.AreEqual(new[] { "B04" }, buffs.Buffs.Select(item => item.SourceId));
        Assert.IsFalse(before.MatchesEffects(buffs.Buffs, Bound(0)));
        Assert.IsTrue(before.MatchesEffects(buffs.Buffs, Bound(4)));
        Assert.IsTrue(before.MatchesEffects(buffs.Buffs));

        var sale = new StorageViewModel(slots, _ => null, buffs.Buffs, Bound(0));
        CollectionAssert.AreEquivalent(new[] { "B04", "SB04" }, sale.LostEffects);
        Assert.IsTrue(sale.MatchesEffects(buffs.Buffs, Bound(0)));
        buffs.ApplyStateChanges(JsonSerializer.SerializeToElement(new { buffs = new[] { active } }));
        Assert.IsFalse(sale.MatchesEffects(buffs.Buffs, Bound(0)));
    }

    [TestCase(0f, 0f, 0f)]
    [TestCase(0.05f, 0.259f, 0f)]
    [TestCase(0.1f, 0.741f, 0.5f)]
    [TestCase(0.15f, 1f, 1f)]
    [TestCase(0.3f, 1f, 1f)]
    public void OutgoingItemArrivesBeforeSlotBounce(float time, float outgoing, float burst)
    {
        Assert.AreEqual(outgoing, StorageMotion.Outgoing(time), 0.001f);
        Assert.AreEqual(burst, StorageMotion.Burst(time), 0.001f);
    }

    [Test]
    public void DetailShowsCountAndOnlySingleSelectedItem()
    {
        StorageSlots slots = Sample();
        var equipment = new EquipmentManager(EquipmentTestData.CreateMasterData());
        var view = new StorageViewModel(slots, equipment.GetDisplay, Array.Empty<BuffStateDto>());
        Guid first = slots[0].InstanceId;
        Guid last = slots[4].InstanceId;
        Assert.AreEqual("보관함 2/5", StorageDetailPopup.CountLabel(slots));
        Assert.AreEqual(last, StorageDetailPopup.SelectedItem(view, new[] { last }).InstanceId);
        Assert.IsNull(StorageDetailPopup.SelectedItem(view, Array.Empty<Guid>()));
        Assert.IsNull(StorageDetailPopup.SelectedItem(view, new[] { first, last }));
        Assert.IsNull(StorageDetailPopup.SelectedItem(view, new[] { Guid.NewGuid() }));
    }

    [Test]
    public void DetailNamesSelectionAndChecksOnlyWhenAllCandidatesAreSelected()
    {
        StorageSlots slots = Sample();
        var equipment = new EquipmentManager(EquipmentTestData.CreateMasterData());
        EquipmentDisplay item = equipment.GetDisplay(slots[0]);
        Assert.AreEqual("장비를 선택하세요.", StorageDetailPopup.NameLabel(Array.Empty<EquipmentDisplay>()));
        Assert.AreEqual($"{item.GradeName}  +3 {item.Name}", StorageDetailPopup.NameLabel(new[] { item }));
        Assert.AreEqual("장비 2개 선택", StorageDetailPopup.NameLabel(new[] { item, item }));
        Assert.AreEqual("+3", StorageSlotView.LevelLabel(item));
        Assert.AreEqual("", StorageSlotView.LevelLabel(null));

        Assert.IsTrue(StorageDetailPopup.IsAllSelected(slots, new[] { slots[0].InstanceId }));
        Assert.IsFalse(StorageDetailPopup.IsAllSelected(slots, new[] { slots[4].InstanceId }));
        var empty = new StorageSlots(Item(null), new EquipmentInstance[5], 5);
        Assert.IsFalse(StorageDetailPopup.IsAllSelected(empty, Array.Empty<Guid>()));
    }

    [Test]
    public void GuideExplainsUnavailableActionsAndKeys()
    {
        var equipment = new EquipmentManager(EquipmentTestData.CreateMasterData());
        StorageViewModel View(StorageSlots slots) => new(slots, equipment.GetDisplay, Array.Empty<BuffStateDto>());
        StorageViewModel view = View(Sample());
        SalePreview Preview(long gold, params int[] slots) => new(slots.Select(i => view.Items[i]).ToArray(),
            gold, 0, SaleConfirmLevel.None, Array.Empty<string>());

        string none = StorageGuide.Detail(view, 0, null);
        StringAssert.Contains("+99 장비는 일괄 판매할 수 없습니다", none);
        Assert.AreEqual("전설 등급 이상 장비 포함", StorageGuide.Detail(view, 1, Preview(10, 4)));
        StringAssert.Contains("보상이 없습니다", StorageGuide.Detail(view, 1, Preview(0, 0)));
        string many = StorageGuide.Detail(view, 2, Preview(10, 0, 0));
        StringAssert.Contains("하나만 선택", many);
        StringAssert.StartsWith($"+3 {view.Items[0].GradeName}, +3 {view.Items[0].GradeName}", many);
        Assert.AreEqual("1~5 선택 · Esc 취소", StorageGuide.Full(view, Preview(10, 0)));
        var blocked = new SalePreview(new[] { view.Items[0] }, 10, 0, SaleConfirmLevel.Blocked, Array.Empty<string>());
        StringAssert.StartsWith("판매 불가", StorageGuide.Full(view, blocked));

        StorageViewModel initial = View(new StorageSlots(Item(null, 3, 3), new EquipmentInstance[5], 5));
        StringAssert.StartsWith("보관한 장비가 없습니다.", StorageGuide.Detail(initial, 0, null));
        StringAssert.StartsWith("교체 불가", StorageGuide.Detail(initial, 1, null).Split('\n')[1]);
    }

    [Test]
    public void CombinedResultKeepsSaleAndSlot()
    {
        var result = JsonSerializer.Deserialize<StorageResponseDto>(
            "{\"action\":\"sell_and_store\",\"slot_index\":4,\"sale\":{\"total_gold\":35},\"is_combo_reset\":true}");
        Assert.AreEqual(4, result.SlotIndex);
        Assert.AreEqual(35, result.Sale.TotalGold);
        Assert.IsTrue(result.IsComboReset);
    }

    private static StorageSlots Sample()
    {
        return new StorageSlots(Item(null), new[] { Item(0), null, null, null, Item(4, 99) }, 5);
    }

    private static EquipmentInstance Item(int? slot, int level = 3, int initial = 0, Guid? id = null, int? order = null)
    {
        return new EquipmentInstance(new EquipmentInstanceDto
        {
            InstanceId = id ?? Guid.NewGuid(),
            SlotIndex = slot,
            StoredOrder = order ?? slot,
            CurrentLevel = level,
            InitialLevel = initial
        });
    }
}
