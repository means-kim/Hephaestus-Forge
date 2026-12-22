using UnityEngine;

// 강화 결과를 받으면 대장간 망치를 한 번 내려친다.
public class HammerView : MonoBehaviour
{
    [SerializeField] private ForgeStageView _forgeStageView;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.StrikeRequested += _forgeStageView.Strike;
    }

    private void OnDestroy()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            _playEnhanceEffectUseCase.StrikeRequested -= _forgeStageView.Strike;
        }
    }
}
