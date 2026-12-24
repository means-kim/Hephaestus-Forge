using System;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class StorageManager
{
    // 전체 상태를 다시 받기 전에도 로그아웃과 회차 전환을 감지한다.
    public Func<(string SessionId, string RunId)> RequestContext { private get; set; }

    private readonly StorageRepository _repository;
    private readonly MasterDataManager _master;
    private readonly EquipmentManager _equipment;
    private readonly BuffManager _buffs;
    private readonly SellManager _sell;
    private readonly ShopManager _shop;
    private readonly CurrencyManager _currency;
    private readonly RelicManager _relics;
    private readonly SynergyManager _synergy;
    private readonly RequestStatusManager _status;

    public StorageManager(StorageRepository repository, MasterDataManager master, EquipmentManager equipment,
        BuffManager buffs, SellManager sell, ShopManager shop, CurrencyManager currency,
        RelicManager relics, SynergyManager synergy, RequestStatusManager status)
    {
        _repository = repository;
        _master = master;
        _equipment = equipment;
        _buffs = buffs;
        _sell = sell;
        _shop = shop;
        _currency = currency;
        _relics = relics;
        _synergy = synergy;
        _status = status;
    }

    public event Action Changed
    {
        add => _equipment.Changed += value;
        remove => _equipment.Changed -= value;
    }

    public event Action<JsonElement> EnhanceChanged;

    public bool Busy { get; private set; }

    public bool Available => !Busy && _sell.CanSell;

    public bool Ready => _equipment.Storage.Count == 5;

    public StorageConfigDto Config => _master.Rules.Get<StorageConfigDto>("equipment", "storage_config");

    public StorageSlots Slots => new(_equipment.Active, _equipment.Storage, Config.SlotCount);

    public StorageViewModel View => CreateView(Slots, null);

    private StorageViewModel CreateView(StorageSlots slots, EquipmentInstance sold)
    {
        // 보관 중인 SB04는 화면용 Buffs에서 숨겨지지만 판매하면 사라진다.
        return new StorageViewModel(slots, _equipment.GetDisplay, _buffs.Buffs, SaleEffects(sold));
    }

    private string[] SaleEffects(EquipmentInstance sold)
    {
        return sold == null ? Array.Empty<string>()
            : _buffs.GetBoundEffects(sold.InstanceId).Select(effect => effect.SourceId).ToArray();
    }

    public IDisposable Pause() => _buffs.PauseTimer();

    public IDisposable LockDragInput() => _status.LockInput();

    public SalePreview Preview(int index) => _sell.Preview(new[] { _equipment.Storage[index] });

    // 판매한 칸은 곧바로 새 장비로 채워지므로 거래 결과의 위치로 강조와 보상 출발점을 정한다.
    public SaleSummary Summary(StorageResponseDto result)
    {
        return new SaleSummary(result.Sale, _currency.Balance, new[] { (result.Sale.Sold[0].EquipmentId, result.SlotIndex) });
    }

    // 개별·일괄 판매 확인 중에는 상점 등 다른 메뉴를 열지 못하게 한다.
    public async UniTask<bool> ConfirmStoredSaleAsync(SalePreview sale, Func<SalePreview, UniTask<bool>> confirm)
    {
        var original = _equipment.Storage;
        var context = RequestContext?.Invoke();
        using var input = _status.LockInput();
        if (confirm == null || !await confirm(sale))
        {
            return false;
        }
        if (original != _equipment.Storage || context != RequestContext?.Invoke())
        {
            return false;
        }

        // 장비 목록을 다시 받지 않아도 보관 중인 SB04 등 판매 경고 대상은 바뀔 수 있다.
        var lost = sale.Equipments.SelectMany(item => _buffs.GetBoundEffects(item.InstanceId))
            .Select(effect => effect.SourceId).ToHashSet();
        return lost.SetEquals(sale.LostEffectIds);
    }

    public async UniTask<RpcResponseDto<StorageResponseDto>> MoveAsync(int from, int to, Func<StorageResponseDto, UniTask> play)
    {
        if (!Ready || !Available)
        {
            return null;
        }
        var slots = Slots;
        if (DragDropResolver.Resolve(slots, DragPoint.StorageSlot, from, DragPoint.StorageSlot, to) != StorageAction.MoveSlot)
        {
            return null;
        }

        var original = _equipment.Storage;
        var context = RequestContext?.Invoke();
        using var pause = Pause();
        using var input = _status.LockInput();
        Busy = true;
        try
        {
            var response = await _repository.MoveAsync(from, to, slots[from].InstanceId, slots[to]?.InstanceId);
            if (context != RequestContext?.Invoke())
            {
                return null;
            }
            // 복원된 회차에는 이전 이동 결과나 거절 안내를 덮지 않는다.
            if (original != _equipment.Storage || slots.Active != _equipment.Active)
            {
                return null;
            }
            if (response?.Success != true)
            {
                return response;
            }

            // 이동 응답에는 강화·재화·버프 변경이 없다. 장비 스냅샷만 적용한다.
            _equipment.ApplySnapshot(ReadMove(response, slots, from, to));
            await play(response.Result);
            return response;
        }
        finally
        {
            Busy = false;
        }
    }

    // 슬롯 이동은 위치만 바꾼다. 같은 ID라도 강화 단계와 장비별 발동 이력을 덮어쓰면 안 된다.
    private static bool SameEquipment(EquipmentInstance before, EquipmentInstanceDto after)
    {
        if (before == null || after == null)
        {
            return before == null && after == null;
        }
        if (before.InstanceId != after.InstanceId || before.StoredOrder != after.StoredOrder)
        {
            return false;
        }
        if (before.CurrentLevel != after.CurrentLevel || before.InitialLevel != after.InitialLevel)
        {
            return false;
        }
        return before.HighestLevel == after.HighestLevel
            && (before.UsedEffects ?? Array.Empty<string>()).SequenceEqual(after.UsedEffects ?? Enumerable.Empty<string>());
    }

    private static EquipmentSnapshotDto ReadMove(RpcResponseDto<StorageResponseDto> response, StorageSlots slots, int from, int to)
    {
        var result = response.Result;
        if (result?.Action != "move" || result.IsComboReset)
        {
            throw new JsonException("보관함 이동 결과가 올바르지 않습니다.");
        }
        if (result.SlotIndex != to || result.StoredEquipmentId != slots[from].InstanceId)
        {
            throw new JsonException("보관함 이동 대상이 일치하지 않습니다.");
        }
        var snapshot = response.StateChanges.Deserialize<EquipmentSnapshotDto>();
        if (snapshot?.Storage?.Count != 5 || !SameEquipment(slots.Active, snapshot.ActiveEquipment))
        {
            throw new JsonException("보관함 이동 응답의 장비 구성이 올바르지 않습니다.");
        }
        for (int i = 0; i < snapshot.Storage.Count; i++)
        {
            var before = slots[i == from ? to : i == to ? from : i];
            var after = snapshot.Storage[i];
            if (!SameEquipment(before, after))
            {
                throw new JsonException("보관함 이동 응답의 장비나 보관 순서가 올바르지 않습니다.");
            }
            if (after != null && after.SlotIndex != i)
            {
                throw new JsonException("보관함 이동 응답의 장비 위치가 올바르지 않습니다.");
            }
        }
        return snapshot;
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> StoreAsync(int index, Func<StorageResponseDto, UniTask> play)
    {
        return RunAsync(index, StorageAction.Store, null, play);
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> SwapAsync(int index,
        Func<StorageViewModel, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        return RunAsync(index, StorageAction.ConfirmSwap, confirm, play);
    }

    public UniTask<RpcResponseDto<StorageResponseDto>> SellAndStoreAsync(int index,
        Func<SalePreview, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        return RunAsync(index, StorageAction.OpenFullManagement, view => ConfirmSaleAsync(index, view, confirm), play);
    }

    private UniTask<bool> ConfirmSaleAsync(int index, StorageViewModel view, Func<SalePreview, UniTask<bool>> confirm)
    {
        SalePreview sale = Preview(index);
        var lost = view.LostEffects;
        SaleConfirmLevel level = SaleConfirmPolicy.Judge(_sell.Config, view.Items[index].Level, lost.Count > 0);
        return level switch
        {
            SaleConfirmLevel.Blocked => UniTask.FromResult(false),
            SaleConfirmLevel.None => UniTask.FromResult(true),
            _ when confirm == null => UniTask.FromResult(false),
            _ => confirm(new SalePreview(sale.Equipments, sale.Gold, sale.Ether, level, lost))
        };
    }

    private async UniTask<RpcResponseDto<StorageResponseDto>> RunAsync(int index, StorageAction action,
        Func<StorageViewModel, UniTask<bool>> confirm, Func<StorageResponseDto, UniTask> play)
    {
        if (!Available || !Ready)
        {
            return null;
        }

        StorageSlots slots = Slots;
        if (action == StorageAction.ConfirmSwap && confirm == null)
        {
            return null;
        }
        if (!slots.CanStore || !slots.Contains(index))
        {
            return null;
        }

        // 만석 화면의 이전 선택으로 빈칸이 생긴 뒤에도 판매하지 않는다.
        if (action == StorageAction.OpenFullManagement && slots.EmptyCount != 0)
        {
            return null;
        }
        EquipmentInstance target = slots[index];
        if ((target == null) != (action == StorageAction.Store))
        {
            return null;
        }

        EquipmentInstance sold = action == StorageAction.OpenFullManagement ? target : null;
        StorageViewModel view = CreateView(slots, sold);
        var context = RequestContext?.Invoke();
        using IDisposable pause = Pause();
        Busy = true;
        try
        {
            if (confirm != null)
            {
                // 확인이 끝나면 이 잠금만 풀고, 다른 요청이 시작됐는지 다시 검사한다.
                using IDisposable confirmation = _status.LockInput();
                if (!await confirm(view))
                {
                    return null;
                }
            }

            // 복구나 다른 거래로 스냅샷이 바뀌었다면 이전 확인은 무효다.
            if (context != RequestContext?.Invoke())
            {
                return null;
            }
            if (!_sell.CanSell || _equipment.Active != slots.Active)
            {
                return null;
            }

            if (!Ready || _equipment.Storage[index] != target)
            {
                return null;
            }

            // 장비가 같아도 확인창에 없던 귀속 효과가 사라질 수 있다.
            if (confirm != null && !view.MatchesEffects(_buffs.Buffs, SaleEffects(sold)))
            {
                return new RpcResponseDto<StorageResponseDto>
                {
                    ErrorCode = RpcErrorCode.VersionConflict,
                    Message = "장비에 적용된 효과가 바뀌었습니다. 다시 확인해 주세요."
                };
            }

            // 공통 요청 잠금이 끝나는 순간에도 장비 반영과 연출까지 입력을 막는다.
            using IDisposable transaction = _status.LockInput();
            var response = action == StorageAction.ConfirmSwap
                ? await _repository.SwapAsync(target.InstanceId, index)
                : await _repository.StoreAsync(slots.Active.InstanceId, index, target?.InstanceId);
            if (context != RequestContext?.Invoke())
            {
                return null;
            }
            if (response?.Success == true)
            {
                if (_equipment.Active != slots.Active || !Ready || _equipment.Storage[index] != target)
                {
                    return null;
                }

                var snapshot = ReadTransfer(response, slots, index, action);
                Apply(response.StateChanges, snapshot);
                _buffs.NotifyReleased(response.Result.BuffEvents);
                await play(response.Result);
            }

            return response;
        }
        finally
        {
            Busy = false;
        }
    }

    // 판매 표시와 이동 연출이 같은 거래를 가리키는지 상태 변경 알림 전에 확인한다.
    private static EquipmentSnapshotDto ReadTransfer(RpcResponseDto<StorageResponseDto> response,
        StorageSlots slots, int index, StorageAction action)
    {
        var result = response.Result;
        string expected = action switch
        {
            StorageAction.ConfirmSwap => "swap",
            StorageAction.OpenFullManagement => "sell_and_store",
            _ => "store"
        };
        if (result?.Action != expected || result.SlotIndex != index)
        {
            throw new JsonException("보관함 처리 종류나 대상 슬롯이 일치하지 않습니다.");
        }
        if (result.StoredEquipmentId != slots.Active.InstanceId)
        {
            throw new JsonException("보관 대상 장비가 일치하지 않습니다.");
        }
        if (action == StorageAction.OpenFullManagement)
        {
            var sold = result.Sale?.Sold;
            if (sold?.Length != 1 || sold[0]?.EquipmentId != slots[index].InstanceId)
            {
                throw new JsonException("판매 후 보관의 판매 대상이 일치하지 않습니다.");
            }
        }

        var snapshot = response.StateChanges.Deserialize<EquipmentSnapshotDto>();
        if (snapshot?.Storage?.Count != 5 || snapshot.ActiveEquipment == null)
        {
            throw new JsonException("보관함 응답의 장비 구성이 올바르지 않습니다.");
        }
        var stored = snapshot.Storage[index];
        if (stored?.InstanceId != result.StoredEquipmentId || stored.SlotIndex != index)
        {
            throw new JsonException("보관된 장비와 이동 대상이 일치하지 않습니다.");
        }
        Guid? active = action == StorageAction.ConfirmSwap ? slots[index].InstanceId : result.NewEquipmentId;
        if (snapshot.ActiveEquipment.InstanceId != active || active == result.StoredEquipmentId)
        {
            throw new JsonException("보관 후 활성 장비가 일치하지 않습니다.");
        }
        return snapshot;
    }

    private void Apply(JsonElement changes, EquipmentSnapshotDto snapshot)
    {
        if (changes.TryGetProperty("relics", out _))
        {
            _relics.Apply(changes.Deserialize<RelicChangesDto>());
        }

        _synergy.ApplyPending(changes.GetProperty("synergy").GetProperty("pending").Deserialize<PendingEffectDto[]>());
        _buffs.ApplyStateChanges(changes);
        _currency.ApplyStateChanges(changes);
        JsonElement enhance = changes.GetProperty("enhance");
        JsonElement preview = enhance.GetProperty("preview");
        if (preview.ValueKind == JsonValueKind.Object)
        {
            _currency.SetEnhanceCost(preview.GetProperty("cost").GetInt64(), preview.GetProperty("is_free").GetBoolean());
        }

        EnhanceChanged?.Invoke(enhance);
        _equipment.ApplySnapshot(snapshot);
        // 상점 변경 알림에서 판매 후 잔액과 새 장비로 구매 가능 여부를 계산한다.
        if (changes.TryGetProperty("shop", out JsonElement shop))
        {
            _shop.Restore(shop.Deserialize<ShopStateDto>());
        }
    }
}
