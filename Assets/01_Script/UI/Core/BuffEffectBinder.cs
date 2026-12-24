using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 강화 결과의 버프 연출과 장비 파괴를 재생한다. 새 장비는 연출이 공개할 때까지 숨긴다.
public class BuffEffectBinder : MonoBehaviour
{
    // 특별 연출에서 원래 장비가 갈라져 부서지기 시작하는 시각. BuffDestructionView와 같다.
    private const float SplitSeconds = 0.45f;
    // 일반 파괴에서 장비가 갈라지기 시작하는 시각
    private const float NormalSplitSeconds = 0.18f;
    private const float MaxFrameSeconds = 0.1f;

    [SerializeField] private BuffEffectView _buffEffectView;
    [SerializeField] private AccountView _accountView;
    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private Transform _equipment;
    [SerializeField] private Image _brokenEquipment;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;
    private GetActiveEquipmentDisplayUseCase _getActiveEquipmentDisplayUseCase;
    private FinalImpactView _finalImpactView;
    private LeaveRunUseCase _leaveRunUseCase;

    // 끝까지 본 연출만 건너뛸 수 있다. 서버에 저장하기 전까지는 이 실행 동안만 기억한다.
    private bool _hasSeenNormal;
    private bool _hasSeenSpecial;
    private EnhancePresentationPlan _finalPlan;
    private BuffUseCase _buffUseCase;
    private Vector3? _hiddenScale;

    // 최종 타격 화면은 프리팹을 배치하기 전에는 없을 수 있다.
    public void Initialize(
        BuffUseCase buffUseCase, RequestStatusManager requestStatusManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase, PlayEquipmentEffectUseCase playEquipmentEffectUseCase,
        GetActiveEquipmentDisplayUseCase getActiveEquipmentDisplayUseCase, FinalImpactView finalImpactView,
        LeaveRunUseCase leaveRunUseCase)
    {
        _buffUseCase = buffUseCase;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _getActiveEquipmentDisplayUseCase = getActiveEquipmentDisplayUseCase;
        _finalImpactView = finalImpactView;
        _leaveRunUseCase = leaveRunUseCase;
        _playEnhanceEffectUseCase.StrikeRequested += CaptureBroken;
        _playEnhanceEffectUseCase.BuffRequested += PlayAsync;
        _buffEffectView.Watched += Remember;
        _buffEffectView.SpecialSkipped += EndFinalImpact;
        _accountView.SignedOut += Forget;
        _leaveRunUseCase.Left += StopEffects;
        _buffEffectView.Initialize(buffUseCase, requestStatusManager);
        _brokenEquipment.enabled = false;
    }

    private void OnDestroy()
    {
        if (_playEnhanceEffectUseCase == null)
        {
            return;
        }

        _playEnhanceEffectUseCase.StrikeRequested -= CaptureBroken;
        _playEnhanceEffectUseCase.BuffRequested -= PlayAsync;
        _buffEffectView.Watched -= Remember;
        _buffEffectView.SpecialSkipped -= EndFinalImpact;
        _accountView.SignedOut -= Forget;
        _leaveRunUseCase.Left -= StopEffects;
    }

    // 결과를 공개할 때는 이미 새 장비이므로 내려치는 순간의 장비 그림을 남겨 둔다.
    private void CaptureBroken(EnhancePresentationPlan plan)
    {
        if (!plan.Result.IsDestroyed)
        {
            return;
        }
        EquipmentDisplay active = _getActiveEquipmentDisplayUseCase.Execute();
        _brokenEquipment.sprite = active == null ? null : _catalog.GetEquipment(active.AssetKey)?.Sprite;
    }

    private async UniTask PlayAsync(EnhancePresentationPlan plan)
    {
        EnhanceResultDto result = plan.Result;
        if (!result.IsDestroyed)
        {
            await PlayEventsAsync(result, null);
            return;
        }

        int session = _buffUseCase.PresentationSession;
        _hiddenScale ??= _equipment.localScale;
        _finalPlan = plan;
        _equipment.localScale = Vector3.zero;
        try
        {
            if (result.IsFinal && !await WaitForFinalStrikeAsync(plan))
            {
                return;
            }

            if (_finalPlan != plan || session != _buffUseCase.PresentationSession)
            {
                return;
            }

            var replacement = _getActiveEquipmentDisplayUseCase.Execute();
            if (replacement == null)
            {
                return;
            }

            if (!result.IsFinal)
            {
                _brokenEquipment.enabled = _brokenEquipment.sprite != null;
            }
            HideBrokenAsync(plan, result.IsFinal ? SplitSeconds : NormalSplitSeconds).Forget();
            await PlayEventsAsync(result, _catalog.GetEquipment(replacement.AssetKey)?.Sprite);
        }
        finally
        {
            if (_finalPlan == plan)
            {
                RestoreEquipment();
            }
        }
    }

    // 모루 위의 장비는 이미 새 장비이므로 최종 타격이 끝날 때까지 부서지기 전의 99강을 대신 그린다.
    private async UniTask<bool> WaitForFinalStrikeAsync(EnhancePresentationPlan plan)
    {
        _brokenEquipment.sprite = _catalog.GetEquipment(_playEquipmentEffectUseCase.GetFinalEvolutionAssetKeys().BeforeKey)?.Sprite;
        _brokenEquipment.enabled = true;
        return _finalImpactView == null || await _finalImpactView.WaitForStrikeAsync(plan);
    }

    // 축복을 건너뛰면 최종 타격 화면도 함께 끝낸다.
    private void EndFinalImpact()
    {
        if (_finalImpactView != null)
        {
            _finalImpactView.OnBlessingSkipped(_finalPlan);
        }
    }

    private UniTask PlayEventsAsync(EnhanceResultDto result, Sprite replacement)
    {
        string inheritance = result.InheritedLevel is int level ? $"파멸과 재탄생 · +{level} 계승" : null;
        return _buffEffectView.PlayAsync(
            result.BuffEvents ?? Array.Empty<BuffEventDto>(), result.IsDestroyed, result.IsFinal,
            _hasSeenNormal, _hasSeenSpecial, replacement, inheritance);
    }

    private async UniTaskVoid HideBrokenAsync(EnhancePresentationPlan plan, float seconds)
    {
        // 파괴 화면처럼 앱이 멈춘 시간과 복귀 첫 프레임의 긴 시간은 세지 않는다.
        float age = 0;
        while (_finalPlan == plan && age < seconds)
        {
            await UniTask.Yield(PlayerLoopTiming.Update, destroyCancellationToken);
            age += Application.isFocused ? Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds) : 0;
        }

        if (_finalPlan == plan)
        {
            _brokenEquipment.enabled = false;
        }
    }

    private void RestoreEquipment()
    {
        _finalPlan = null;
        if (_hiddenScale is Vector3 scale)
        {
            _hiddenScale = null;
            _brokenEquipment.enabled = false;
            _equipment.localScale = scale;
        }
    }

    private void Remember(bool isSpecial)
    {
        _hasSeenNormal |= !isSpecial;
        _hasSeenSpecial |= isSpecial;
    }

    // 꺼질 때 남은 연출과 입력 잠금을 정리한다. 다음 회차를 위해 바로 다시 켠다.
    private void StopEffects()
    {
        RestoreEquipment();
        _buffEffectView.enabled = false;
        _buffEffectView.enabled = true;
    }

    // 시청 기록은 계정마다 다르다.
    private void Forget()
    {
        RestoreEquipment();
        _hasSeenNormal = false;
        _hasSeenSpecial = false;
    }
}
