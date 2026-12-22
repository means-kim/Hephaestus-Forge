using System;
using Cysharp.Threading.Tasks;

// 99강에서 홀드를 끝냈을 때 최종 강화를 한 번 요청한다.
public class FinalEnhanceUseCase
{
    private readonly EnhanceManager _enhanceManager;
    private readonly PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;

    public FinalEnhanceUseCase(EnhanceManager enhanceManager, PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        _enhanceManager = enhanceManager;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
    }

    public bool CanExecute => _enhanceManager.Judge(true) == EnhanceBlock.None;

    public async UniTask ExecuteAsync()
    {
        if (CanExecute)
        {
            await _enhanceManager.EnhanceFinalAsync(
                Guid.NewGuid(), _playEnhanceEffectUseCase.StrikeAsync, _playEnhanceEffectUseCase.RevealAsync);
        }
    }
}
