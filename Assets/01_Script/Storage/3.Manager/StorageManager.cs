using System;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class StorageManager
{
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

    public SaleSummary Summary(SellResponseDto sale) => _sell.CreateSummary(sale);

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
        if (!slots.CanStore || !slots.Contains(index))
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
            if (response?.Success == true)
            {
                if (_equipment.Active != slots.Active || !Ready || _equipment.Storage[index] != target)
                {
                    return null;
                }

                Apply(response.StateChanges);
                await play(response.Result);
            }

            return response;
        }
        finally
        {
            Busy = false;
        }
    }

    private void Apply(JsonElement changes)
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
        _equipment.ApplyStateChanges(changes);
        // 상점 변경 알림에서 판매 후 잔액과 새 장비로 구매 가능 여부를 계산한다.
        if (changes.TryGetProperty("shop", out JsonElement shop))
        {
            _shop.Restore(shop.Deserialize<ShopStateDto>());
        }
    }
}
