using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 강화 상태와 서버 미리보기를 보관하고 요청, 상태 반영, 연출, 대기를 차례로 진행한다.
public class EnhanceManager
{
    private const string StateKey = "enhance";
    private const string PreviewKey = "preview";
    private const string ComboKey = "combo";
    private const string TargetKey = "target_level";

    private readonly EnhanceRepository _enhanceRepository;
    private readonly MasterDataManager _masterDataManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly CurrencyManager _currencyManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly BuffManager _buffManager;
    private readonly SellManager _sellManager;
    private readonly RunStateManager _runStateManager;
    private readonly Func<double> _getNowMs;
    private readonly EnhanceStateMachine _stateMachine = new();
    private EnhanceStateDto _data = new();
    private Guid? _activeId;

    public EnhanceManager(
        EnhanceRepository enhanceRepository, MasterDataManager masterDataManager, GameRequestManager gameRequestManager,
        RequestStatusManager requestStatusManager, CurrencyManager currencyManager, EquipmentManager equipmentManager,
        BuffManager buffManager, SellManager sellManager, RunStateManager runStateManager, Func<double> getNowMs)
    {
        _enhanceRepository = enhanceRepository;
        _masterDataManager = masterDataManager;
        _requestStatusManager = requestStatusManager;
        _currencyManager = currencyManager;
        _equipmentManager = equipmentManager;
        _buffManager = buffManager;
        _sellManager = sellManager;
        _runStateManager = runStateManager;
        _getNowMs = getNowMs;
        gameRequestManager.StateChangesReceived += ReceiveStateChanges;
        _runStateManager.Restored += _ =>
        {
            Cancelled?.Invoke();
            Restored?.Invoke();
        };
        _equipmentManager.Changed += CancelOnSwap;
        _stateMachine.Changed += Notify;
        _equipmentManager.Changed += Notify;
        _buffManager.Changed += Notify;
        // 비용 설정도 Changed를 발생시키므로 잔액만 바뀐 경우를 구분한다.
        long? gold = _currencyManager.Balance?.Gold;
        _currencyManager.Changed += () =>
        {
            long? current = _currencyManager.Balance?.Gold;
            if (gold != current)
            {
                gold = current;
                Notify();
            }
        };
    }

    // 진행 단계, 미리보기, 콤보나 목표가 바뀌면 알린다.
    public event Action Changed;

    // 새 게임, 이어하기, 다시 맞추기로 전체 상태를 다시 받았다.
    public event Action Restored;

    // 교체, 보관, 판매나 회차 전환으로 이전 타격의 연출이 화면의 검과 맞지 않게 됐다.
    public event Action Cancelled;

    internal (int Session, Guid? EquipmentId) InputTarget =>
        (_buffManager.Presentation.Session, _equipmentManager.Active?.InstanceId);

    public EnhanceState State => _stateMachine.GetState(_equipmentManager.Active, _data.PausedEquipmentId);

    public EnhanceConfigDto Config =>
        _masterDataManager.Rules.Get<EnhanceConfigDto>(EnhanceConfigDto.SystemType, EnhanceConfigDto.ContentId);

    public int? TargetLevel => _data.TargetLevel;

    public long Cost => _data.Preview?.Cost ?? 0;

    public EnhanceDisplay GetDisplay()
    {
        // 장비와 미리보기 중 어느 쪽이 먼저 도착해도 서로 다른 검의 수치를 함께 표시하지 않는다.
        var active = _equipmentManager.Active;
        bool pending = _data.Preview != null && !EnhanceGate.Matches(active, _data.Preview, active?.CurrentLevel == 99);
        ProbabilityBreakdown breakdown = pending || _data.Preview == null
            ? null : new ProbabilityBreakdown(_data.Preview, !_buffManager.HasActiveTimer);
        int tier = _data.Combo > 0 ? ComboTier.Get(ComboTier.Read(_masterDataManager.Rules), _data.Combo) : 0;
        return new EnhanceDisplay(State, _data, breakdown, _currencyManager.Balance?.Gold, tier, pending);
    }

    // 목표 창이 열린 동안에는 강화하지 않는다(ENH-EX-07).
    public bool IsTargetOpen { get; set; }

    public EnhanceBlock Judge(bool isFinal)
    {
        if (!EnhanceGate.Matches(_equipmentManager.Active, _data.Preview, isFinal))
        {
            return EnhanceBlock.Unavailable;
        }
        EnhanceState required = isFinal ? EnhanceState.TargetReached : EnhanceState.Idle;
        return EnhanceGate.Judge(State, required, _data.Preview, IsTargetOpen || !_sellManager.CanSell);
    }

    public bool WarnsAutoSale(int level)
    {
        return TargetLevelRule.WarnsAutoSale(Config, level, _equipmentManager.Storage);
    }

    // 다른 기능의 응답과 load_game에도 온다. 기능마다 일부 값만 보내므로 오지 않은 값은 그대로 둔다.
    public void ApplyStateChanges(JsonElement stateChanges)
    {
        if (!stateChanges.TryGetProperty(StateKey, out JsonElement enhance) || !enhance.TryGetProperty(PreviewKey, out _))
        {
            return;
        }

        Merge(enhance);
        if (_data.Preview != null)
        {
            _currencyManager.SetEnhanceCost(_data.Preview.Cost, _data.Preview.IsFree);
        }

        Notify();
    }

    // Judge가 None일 때만 부른다. strike는 타격까지, reveal은 결과 공개부터의 연출이다.
    public UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceAsync(
        PlayTimeDto playTime,
        Func<EnhancePresentationPlan, UniTask> strike, Func<EnhancePresentationPlan, UniTask> reveal)
    {
        Guid equipmentId = _equipmentManager.Active.InstanceId;
        return RunAsync(
            () => _enhanceRepository.EnhanceAsync(equipmentId, _buffManager.TimerSample, playTime), strike, reveal);
    }

    public UniTask<RpcResponseDto<EnhanceResultDto>> EnhanceFinalAsync(
        Guid attemptId, PlayTimeDto playTime,
        Func<EnhancePresentationPlan, UniTask> strike, Func<EnhancePresentationPlan, UniTask> reveal)
    {
        Guid equipmentId = _equipmentManager.Active.InstanceId;
        return RunAsync(
            () => _enhanceRepository.EnhanceFinalAsync(equipmentId, attemptId, _buffManager.TimerSample, playTime), strike, reveal);
    }

    // 다른 요청이나 연출 중에는 목표를 저장하지 못한다.
    public bool CanSetTarget => !_requestStatusManager.IsInputLocked;

    // 다른 요청이나 연출 중이면 null을 돌려준다.
    public async UniTask<RpcResponseDto<JsonElement>> SetTargetAsync(int? targetLevel, bool isEnabled)
    {
        return CanSetTarget
            ? await _enhanceRepository.UpdateTargetAsync(targetLevel, isEnabled)
            : null;
    }

    private async UniTask<RpcResponseDto<EnhanceResultDto>> RunAsync(
        Func<UniTask<RpcResponseDto<EnhanceResultDto>>> send,
        Func<EnhancePresentationPlan, UniTask> strike, Func<EnhancePresentationPlan, UniTask> reveal)
    {
        double acceptedMs = _getNowMs();
        var target = InputTarget;
        // 접수 시점부터 통신 정지가 풀린 뒤의 연출 판단까지 한 토큰으로 잇는다.
        using IDisposable pause = _buffManager.PauseTimer();
        _stateMachine.Enter(EnhanceState.Requesting);
        try
        {
            RpcResponseDto<EnhanceResultDto> response = await send();
            if (target != InputTarget)
            {
                return null;
            }
            if (response?.Success == true)
            {
                bool applied = await PresentAsync(response, strike, reveal, pause, target);
                // 폐기한 최종 성공으로 교체된 검의 회차를 종료하지 않는다.
                if (!applied || target.Session != InputTarget.Session)
                {
                    return null;
                }
            }

            // 토큰은 중복 반환에 안전하다. 입력 대기 중에는 시간을 차감한다.
            pause.Dispose();
            _stateMachine.Enter(EnhanceState.Cooldown);
            double remainingMs = EnhanceCooldownPolicy.GetRemainingMs(acceptedMs, Config.InputCooldown, _getNowMs());
            if (remainingMs > 0)
            {
                await UniTask.Delay(TimeSpan.FromMilliseconds(remainingMs), DelayType.Realtime);
            }

            return response;
        }
        finally
        {
            _stateMachine.Enter(EnhanceState.Idle);
        }
    }

    private async UniTask<bool> PresentAsync(
        RpcResponseDto<EnhanceResultDto> response,
        Func<EnhancePresentationPlan, UniTask> strike, Func<EnhancePresentationPlan, UniTask> reveal, IDisposable pause,
        (int Session, Guid? EquipmentId) target)
    {
        EnhancePresentationPlan plan = CreatePlan(response);
        if (!plan.IsBlocking)
        {
            pause.Dispose();
            // 일반 결과는 바로 반영하고 연출은 다음 입력과 겹쳐 재생한다.
            Apply(response.StateChanges);
            StrikeAndRevealAsync(plan, strike, reveal, target).Forget();
            return true;
        }

        using IDisposable inputLock = _requestStatusManager.LockInput();
        _stateMachine.Enter(plan.IsSpecial ? EnhanceState.SpecialAnimating : EnhanceState.Animating);
        bool applied = false;
        try
        {
            // 타격하기 전에 결과가 보이지 않게 한다.
            await strike(plan);
        }
        finally
        {
            // 타격을 기다리는 동안 다른 검으로 교체됐으면 이전 응답으로 되돌리지 않는다.
            if (target == InputTarget)
            {
                Apply(response.StateChanges);
                applied = true;
            }
        }

        // 실제 파괴·자동 판매·보관은 이 응답 자체가 새 검을 지급한다.
        if (applied && target.Session == InputTarget.Session)
        {
            await reveal(plan);
        }
        return applied;
    }

    private async UniTask StrikeAndRevealAsync(
        EnhancePresentationPlan plan, Func<EnhancePresentationPlan, UniTask> strike, Func<EnhancePresentationPlan, UniTask> reveal,
        (int Session, Guid? EquipmentId) target)
    {
        if (target != InputTarget)
        {
            return;
        }
        await strike(plan);
        if (target == InputTarget)
        {
            await reveal(plan);
        }
    }

    private EnhancePresentationPlan CreatePlan(RpcResponseDto<EnhanceResultDto> response)
    {
        var result = response.Result;
        EnhanceComboTierDto[] tiers = ComboTier.Read(_masterDataManager.Rules);
        return new EnhancePresentationPlan(
            result, _equipmentManager.Compare(result.LevelBefore, result.LevelAfter),
            ComboTier.Get(tiers, result.NewCombo), ComboTier.Get(tiers, result.PreviousCombo), response.RequestId);
    }

    private void Apply(JsonElement stateChanges)
    {
        ApplyStateChanges(stateChanges);
        _runStateManager.Apply(stateChanges);
    }

    private void Merge(JsonElement enhance)
    {
        var received = enhance.Deserialize<EnhanceStateDto>();
        if (enhance.TryGetProperty(TargetKey, out _))
        {
            _data = received;
            return;
        }

        _data.Preview = received.Preview;
        if (enhance.TryGetProperty(ComboKey, out _))
        {
            _data.Combo = received.Combo;
            _data.PausedEquipmentId = received.PausedEquipmentId;
        }
    }

    // 강화 응답은 연출 순서에 맞춰 직접 반영한다.
    private void ReceiveStateChanges(JsonElement stateChanges)
    {
        bool hasState = stateChanges.ValueKind == JsonValueKind.Object;
        if (hasState && State != EnhanceState.Requesting)
        {
            ApplyStateChanges(stateChanges);
        }
    }

    private void CancelOnSwap()
    {
        Guid? activeId = _equipmentManager.Active?.InstanceId;
        if (activeId == _activeId)
        {
            return;
        }

        _activeId = activeId;
        // 파괴와 자동 보관·판매로 받은 새 검은 그 강화의 결과 연출이 이어서 보여 준다.
        if (State is not (EnhanceState.Animating or EnhanceState.SpecialAnimating))
        {
            Cancelled?.Invoke();
        }
    }

    private void Notify()
    {
        Changed?.Invoke();
    }
}
