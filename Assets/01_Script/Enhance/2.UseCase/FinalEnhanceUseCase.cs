using System;
using Cysharp.Threading.Tasks;

// 99강에서 홀드를 끝냈을 때 최종 강화를 한 번 요청한다.
public class FinalEnhanceUseCase
{
    private readonly EnhanceManager _enhanceManager;
    private readonly PlayTimeManager _playTimeManager;
    private readonly RunManager _runManager;
    private readonly PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;

    public FinalEnhanceUseCase(
        EnhanceManager enhanceManager, PlayTimeManager playTimeManager, RunManager runManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        _enhanceManager = enhanceManager;
        _playTimeManager = playTimeManager;
        _runManager = runManager;
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
    }

    public bool CanExecute => _enhanceManager.Judge(true) == EnhanceBlock.None;

    public async UniTask ExecuteAsync()
    {
        if (!CanExecute)
        {
            return;
        }

        RpcResponseDto<EnhanceResultDto> response = await _enhanceManager.EnhanceFinalAsync(
            Guid.NewGuid(), _playTimeManager.Current,
            _playEnhanceEffectUseCase.StrikeAsync, _playEnhanceEffectUseCase.RevealAsync);
        // 클리어하면 서버에서 회차가 끝난다. 엔딩과 결과 화면이 생기기 전까지는 연출 뒤에 타이틀로 나간다.
        if (response?.Result?.IsCleared == true)
        {
            _runManager.Leave();
        }
    }
}
