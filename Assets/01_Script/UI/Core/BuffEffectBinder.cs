using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

// 강화 결과의 버프 연출과 장비 파괴를 재생한다. 새 장비는 연출이 공개할 때까지 숨긴다.
public class BuffEffectBinder : MonoBehaviour
{
    // 특별 연출에서 원래 장비가 갈라져 부서지기 시작하는 시각. BuffDestructionView와 같다.
    private const float SplitSeconds = 0.45f;

    [SerializeField] private BuffEffectView _buffEffectView;
    [SerializeField] private AccountView _accountView;
    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private Transform _equipment;
    [SerializeField] private Image _brokenEquipment;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private PlayEquipmentEffectUseCase _playEquipmentEffectUseCase;
    private GetActiveEquipmentDisplayUseCase _getActiveEquipmentDisplayUseCase;
    private FinalImpactView _finalImpactView;

    // 끝까지 본 연출만 건너뛸 수 있다. 서버에 저장하기 전까지는 이 실행 동안만 기억한다.
    private bool _hasSeenNormal;
    private bool _hasSeenSpecial;
    private bool _hasWatched;

    // 최종 타격 화면은 프리팹을 배치하기 전에는 없을 수 있다.
    public void Initialize(
        BuffUseCase buffUseCase, RequestStatusManager requestStatusManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase, PlayEquipmentEffectUseCase playEquipmentEffectUseCase,
        GetActiveEquipmentDisplayUseCase getActiveEquipmentDisplayUseCase, FinalImpactView finalImpactView)
    {
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEquipmentEffectUseCase = playEquipmentEffectUseCase;
        _getActiveEquipmentDisplayUseCase = getActiveEquipmentDisplayUseCase;
        _finalImpactView = finalImpactView;
        _playEnhanceEffectUseCase.BuffRequested += PlayAsync;
        _buffEffectView.Watched += Remember;
        _accountView.SignedOut += Forget;
        _buffEffectView.Initialize(buffUseCase, requestStatusManager);
        _brokenEquipment.enabled = false;
    }

    private void OnDestroy()
    {
        if (_playEnhanceEffectUseCase == null)
        {
            return;
        }

        _playEnhanceEffectUseCase.BuffRequested -= PlayAsync;
        _buffEffectView.Watched -= Remember;
        _accountView.SignedOut -= Forget;
    }

    private async UniTask PlayAsync(EnhancePresentationPlan plan)
    {
        EnhanceResultDto result = plan.Result;
        if (!result.IsDestroyed)
        {
            await PlayEventsAsync(result, null);
            return;
        }

        Vector3 scale = _equipment.localScale;
        _equipment.localScale = Vector3.zero;
        try
        {
            if (result.IsFinal && !await WaitForFinalStrikeAsync(plan))
            {
                return;
            }

            _hasWatched = false;
            await PlayEventsAsync(result, _catalog.GetEquipment(_getActiveEquipmentDisplayUseCase.Execute().AssetKey)?.Sprite);
            NotifySkip(plan);
        }
        finally
        {
            _brokenEquipment.enabled = false;
            _equipment.localScale = scale;
        }
    }

    // 모루 위의 장비는 이미 새 장비이므로 최종 타격이 끝날 때까지 부서지기 전의 99강을 대신 그린다.
    private async UniTask<bool> WaitForFinalStrikeAsync(EnhancePresentationPlan plan)
    {
        _brokenEquipment.sprite = _catalog.GetEquipment(_playEquipmentEffectUseCase.GetFinalEvolutionAssetKeys().BeforeKey)?.Sprite;
        _brokenEquipment.enabled = true;
        if (_finalImpactView != null && !await _finalImpactView.WaitForStrikeAsync(plan))
        {
            return false;
        }

        HideBrokenAsync().Forget();
        return true;
    }

    // 축복이 있는데 끝까지 보지 않았다면 건너뛴 것이므로 최종 타격 화면도 함께 끝낸다.
    private void NotifySkip(EnhancePresentationPlan plan)
    {
        bool hasBlessing = (plan.Result.BuffEvents ?? Array.Empty<BuffEventDto>()).Any(item => item.Type == "acquire");
        bool isSkipped = hasBlessing && !_hasWatched;
        if (_finalImpactView != null && isSkipped)
        {
            _finalImpactView.OnBlessingSkipped(plan);
        }
    }

    private UniTask PlayEventsAsync(EnhanceResultDto result, Sprite replacement)
    {
        string inheritance = result.InheritedLevel is int level ? $"파멸과 재탄생 · +{level} 계승" : null;
        return _buffEffectView.PlayAsync(
            result.BuffEvents ?? Array.Empty<BuffEventDto>(), result.IsDestroyed, result.IsFinal,
            _hasSeenNormal, _hasSeenSpecial, replacement, inheritance);
    }

    private async UniTaskVoid HideBrokenAsync()
    {
        await UniTask.Delay(
            TimeSpan.FromSeconds(SplitSeconds), DelayType.Realtime, cancellationToken: destroyCancellationToken);
        _brokenEquipment.enabled = false;
    }

    private void Remember(bool isSpecial)
    {
        _hasWatched = true;
        _hasSeenNormal |= !isSpecial;
        _hasSeenSpecial |= isSpecial;
    }

    // 시청 기록은 계정마다 다르다.
    private void Forget()
    {
        _hasSeenNormal = false;
        _hasSeenSpecial = false;
    }
}
