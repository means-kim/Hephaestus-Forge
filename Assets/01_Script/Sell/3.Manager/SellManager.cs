using System;
using System.Collections.Generic;
using System.Linq;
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
    private readonly BuffManager _buffManager;
    private readonly ShopManager _shopManager;
    private readonly RunStateManager _runStateManager;

    public SellManager(
        SellRepository sellRepository, MasterDataManager masterDataManager, RequestStatusManager requestStatusManager,
        CurrencyManager currencyManager, EquipmentManager equipmentManager, RelicManager relicManager,
        BuffManager buffManager, ShopManager shopManager, RunStateManager runStateManager)
    {
        _sellRepository = sellRepository;
        _masterDataManager = masterDataManager;
        _requestStatusManager = requestStatusManager;
        _currencyManager = currencyManager;
        _equipmentManager = equipmentManager;
        _relicManager = relicManager;
        _buffManager = buffManager;
        _shopManager = shopManager;
        _runStateManager = runStateManager;
    }

    public event Action<SaleState> StateChanged;

    public event Action RelicMoved
    {
        add => _relicManager.Moved += value;
        remove => _relicManager.Moved -= value;
    }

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
        if (ids.Count > Config.MaxBulkSaleCount || ids.Distinct().Count() != ids.Count)
        {
            return UniTask.FromResult<RpcResponseDto<SellResponseDto>>(null);
        }

        if (equipments.Any(item => !BulkSaleSelection.CanSelect(item, Config)))
        {
            return UniTask.FromResult<RpcResponseDto<SellResponseDto>>(null);
        }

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

        var selected = equipments.Where(item => item.SlotIndex.HasValue)
            .Select(item => (item.InstanceId, item.SlotIndex.Value)).ToArray();
        SalePreview preview = Preview(equipments);
        if (preview.ConfirmLevel == SaleConfirmLevel.Blocked)
        {
            return null;
        }

        // 확인, 응답 대기와 연출이 끝날 때까지 B02를 멈춘다.
        int session = _buffManager.Presentation.Session;
        using IDisposable pause = _buffManager.PauseTimer();
        try
        {
            if (preview.ConfirmLevel != SaleConfirmLevel.None)
            {
                bool confirmed;
                using (_requestStatusManager.LockInput())
                {
                    SetState(SaleState.AwaitingConfirmation);
                    confirmed = await confirm(preview);
                }
                // 확인창의 잠금만 반환한 뒤 외부 잠금을 다시 검사한다.
                if (!confirmed || IsBlockedByOthers || session != _buffManager.Presentation.Session
                    || !MatchesConfirmation(equipments, preview))
                {
                    return null;
                }
            }

            SetState(SaleState.Requesting);
            RpcResponseDto<SellResponseDto> response = await send();
            if (session != _buffManager.Presentation.Session)
            {
                return null;
            }
            if (response?.Success == true)
            {
                using IDisposable animationLock = _requestStatusManager.LockInput();
                _runStateManager.Apply(response.StateChanges);
                _buffManager.NotifyReleased(response.Result.BuffEvents);
                SetState(SaleState.Animating);
                await play(new SaleSummary(response.Result, _currencyManager.Balance, selected));
            }

            return response;
        }
        finally
        {
            SetState(SaleState.Idle);
        }
    }

    // 확인 중 수신한 상태가 대상이나 정산을 바꾸면 원래 동의로 판매하지 않는다.
    private bool MatchesConfirmation(IReadOnlyList<EquipmentInstance> equipments, SalePreview shown)
    {
        foreach (var item in equipments)
        {
            var current = item.SlotIndex.HasValue
                ? _equipmentManager.Storage.FirstOrDefault(stored => stored?.SlotIndex == item.SlotIndex)
                : _equipmentManager.Active;
            if (current == null || current.InstanceId != item.InstanceId
                || current.CurrentLevel != item.CurrentLevel || current.InitialLevel != item.InitialLevel)
            {
                return false;
            }
        }

        var latest = Preview(equipments);
        return latest.Gold == shown.Gold && latest.Ether == shown.Ether
            && latest.ConfirmLevel == shown.ConfirmLevel
            && latest.LostEffectIds.Count == shown.LostEffectIds.Count
            && latest.LostEffectIds.All(shown.LostEffectIds.Contains);
    }

    private void SetState(SaleState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }
}
