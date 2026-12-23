using Cysharp.Threading.Tasks;
using UnityEngine;

// 유물이나 콤보가 바뀌면 시너지 화면을 다시 그리고, 강화에서 실제로 발동한 시너지를 재생한다.
public class SynergyBinder : MonoBehaviour
{
    [SerializeField] private SynergyPanelView _synergyPanelView;

    private GetSynergyStatusUseCase _getSynergyStatusUseCase;
    private GetRelicSummaryUseCase _getRelicSummaryUseCase;
    private GetSynergyInfoUseCase _getSynergyInfoUseCase;
    private GetRelicInfoUseCase _getRelicInfoUseCase;
    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;
    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private RelicBarBinder _relicBarBinder;

    public void Initialize(
        GetSynergyStatusUseCase getSynergyStatusUseCase, GetRelicSummaryUseCase getRelicSummaryUseCase,
        GetSynergyInfoUseCase getSynergyInfoUseCase, GetRelicInfoUseCase getRelicInfoUseCase,
        GetEnhanceDisplayUseCase getEnhanceDisplayUseCase, PlayEnhanceEffectUseCase playEnhanceEffectUseCase,
        RelicBarBinder relicBarBinder)
    {
        _getSynergyStatusUseCase = getSynergyStatusUseCase;
        _getRelicSummaryUseCase = getRelicSummaryUseCase;
        _getSynergyInfoUseCase = getSynergyInfoUseCase;
        _getRelicInfoUseCase = getRelicInfoUseCase;
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _relicBarBinder = relicBarBinder;
        _relicBarBinder.Refreshed += Refresh;
        _playEnhanceEffectUseCase.ResultRequested += PlayTriggers;
    }

    private void OnDestroy()
    {
        if (_playEnhanceEffectUseCase == null)
        {
            return;
        }

        _relicBarBinder.Refreshed -= Refresh;
        _playEnhanceEffectUseCase.ResultRequested -= PlayTriggers;
    }

    // 구매로 완성한 시너지를 상점이 유물 획득 연출 다음에 재생한다.
    public UniTask CompleteAsync(SynergyChangeDto change)
    {
        return _synergyPanelView.CompleteAsync(change);
    }

    private void Refresh()
    {
        // 기획 데이터는 회차에 들어간 뒤에 있고 회차마다 버전이 다를 수 있으므로 그때마다 넘긴다.
        _synergyPanelView.Initialize(
            _getSynergyStatusUseCase, _getRelicSummaryUseCase, _getSynergyInfoUseCase.Config,
            _getSynergyInfoUseCase.GetSynergy, relicId => _getRelicInfoUseCase.GetRelic(relicId).Name,
            _getSynergyInfoUseCase.GetHint, () => _getEnhanceDisplayUseCase.Execute().Combo);
        _synergyPanelView.RefreshAsync().Forget();
    }

    private void PlayTriggers(EnhancePresentationPlan plan)
    {
        _synergyPanelView.PlayTriggers(plan.TriggeredSynergyIds);
    }
}
