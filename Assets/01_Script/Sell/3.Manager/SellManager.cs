using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 판매 가격을 미리 보여 주고 확인, 요청, 상태 반영, 연출을 차례로 진행한다.
public class SellManager
{
    private readonly SellRepository _sellRepository;
    private readonly MasterDataManager _masterDataManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly CurrencyManager _currencyManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly RelicManager _relicManager;
    private readonly SynergyManager _synergyManager;
    private readonly BuffManager _buffManager;
    private readonly ShopManager _shopManager;

    public SellManager(
        SellRepository sellRepository, MasterDataManager masterDataManager, RequestStatusManager requestStatusManager,
        CurrencyManager currencyManager, EquipmentManager equipmentManager, RelicManager relicManager,
        SynergyManager synergyManager, BuffManager buffManager, ShopManager shopManager)
    {
        _sellRepository = sellRepository;
        _masterDataManager = masterDataManager;
        _requestStatusManager = requestStatusManager;
        _currencyManager = currencyManager;
        _equipmentManager = equipmentManager;
        _relicManager = relicManager;
        _synergyManager = synergyManager;
        _buffManager = buffManager;
        _shopManager = shopManager;
    }

    public event Action<SaleState> StateChanged;

    public SaleState State { get; private set; }

    // 상점을 열어 둔 동안에는 판매하지 않는다.
    public bool CanSell => State == SaleState.Idle && !IsBlockedByOthers;

    public SellConfigDto Config =>
        _masterDataManager.Rules.Get<SellConfigDto>(SellConfigDto.SystemType, SellConfigDto.ContentId);

    private bool IsBlockedByOthers => _requestStatusManager.IsInputLocked || _shopManager.State != ShopState.Closed;

    public SalePreview Preview(IReadOnlyList<EquipmentInstance> equipments)
    {
        RelicStatSummary relics = _relicManager.GetSlots().Summary(0);
        int extraEther = (int)relics.Get("extra_ether");
        long gold = 0;
        int ether = 0;
        foreach (EquipmentInstance equipment in equipments.Where(CanEarn))
        {
            var price = _masterDataManager.Rules.Get<SellPriceDto>(
                SellConfigDto.SystemType, SellPriceDto.ContentId, equipment.CurrentLevel);
            gold += SalePriceCalculator.Calculate(price.BaseSellPrice, relics.SaleMultiplier, Config.MaxSaleMultiplier);
            ether += EtherRewardCalculator.Calculate(price.BaseEtherReward, extraEther);
        }

        List<string> lostEffectIds = equipments
            .SelectMany(equipment => _buffManager.GetBoundEffects(equipment.InstanceId))
            .Select(buff => buff.SourceId).Distinct().ToList();
        SaleConfirmLevel confirmLevel = SaleConfirmPolicy.Judge(
            Config, equipments.Max(equipment => equipment.CurrentLevel), lostEffectIds.Count > 0);
        return new SalePreview(
            equipments.Select(_equipmentManager.GetDisplay).ToList(), gold, ether, confirmLevel, lostEffectIds);
    }

    public UniTask<RpcResponseDto<SellResponseDto>> SellAsync(
        EquipmentInstance equipment, Func<SalePreview, UniTask<bool>> confirm, Func<SaleSummary, UniTask> play)
    {
        return RunAsync(new[] { equipment }, () => _sellRepository.SellAsync(equipment.InstanceId), confirm, play);
    }

    public UniTask<RpcResponseDto<SellResponseDto>> SellBatchAsync(
        IReadOnlyList<EquipmentInstance> equipments, Func<SalePreview, UniTask<bool>> confirm, Func<SaleSummary, UniTask> play)
    {
        List<Guid> ids = equipments.Select(equipment => equipment.InstanceId).ToList();
        return RunAsync(equipments, () => _sellRepository.SellBatchAsync(ids), confirm, play);
    }

    // 자동 판매와 판매 후 보관도 상태를 반영한 뒤 이 함수로 연출 값을 만든다.
    public SaleSummary CreateSummary(SellResponseDto response)
    {
        return new SaleSummary(response, _currencyManager.Balance);
    }

    private static bool CanEarn(EquipmentInstance equipment)
    {
        return SaleKindJudge.IsNormal(equipment) && EquipmentActionPolicy.CanSellOrStore(equipment);
    }

    // 취소했거나 지금 팔 수 없으면 null을 돌려준다.
    private async UniTask<RpcResponseDto<SellResponseDto>> RunAsync(
        IReadOnlyList<EquipmentInstance> equipments, Func<UniTask<RpcResponseDto<SellResponseDto>>> send,
        Func<SalePreview, UniTask<bool>> confirm, Func<SaleSummary, UniTask> play)
    {
        if (!CanSell || equipments.Count == 0)
        {
            return null;
        }

        SalePreview preview = Preview(equipments);
        if (preview.ConfirmLevel == SaleConfirmLevel.Blocked)
        {
            return null;
        }

        // 확인, 응답 대기와 연출이 끝날 때까지 B02를 멈춘다.
        using IDisposable pause = _buffManager.PauseTimer();
        try
        {
            if (preview.ConfirmLevel != SaleConfirmLevel.None)
            {
                SetState(SaleState.AwaitingConfirmation);
                if (!await confirm(preview))
                {
                    return null;
                }
            }

            SetState(SaleState.Requesting);
            RpcResponseDto<SellResponseDto> response = await send();
            if (response?.Success == true)
            {
                ApplyStateChanges(response.StateChanges);
                SetState(SaleState.Animating);
                await play(CreateSummary(response.Result));
            }

            return response;
        }
        finally
        {
            SetState(SaleState.Idle);
        }
    }

    private void ApplyStateChanges(JsonElement stateChanges)
    {
        if (stateChanges.TryGetProperty("relics", out _))
        {
            _relicManager.Apply(stateChanges.Deserialize<RelicChangesDto>());
        }

        _synergyManager.ApplyPending(
            stateChanges.GetProperty("synergy").GetProperty("pending").Deserialize<PendingEffectDto[]>());
        _buffManager.ApplyStateChanges(stateChanges);
        _equipmentManager.ApplyStateChanges(stateChanges);
        _currencyManager.ApplyStateChanges(stateChanges);
        JsonElement preview = stateChanges.GetProperty("enhance").GetProperty("preview");
        if (preview.ValueKind == JsonValueKind.Object)
        {
            _currencyManager.SetEnhanceCost(
                preview.GetProperty("cost").GetInt64(), preview.GetProperty("is_free").GetBoolean());
        }

        if (stateChanges.TryGetProperty("shop", out JsonElement shop))
        {
            _shopManager.Restore(shop.Deserialize<ShopStateDto>());
        }
    }

    private void SetState(SaleState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }
}
