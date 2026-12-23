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

        string runId = _runManager.Run?.RunId;
        RpcResponseDto<EnhanceResultDto> response = await _enhanceManager.EnhanceFinalAsync(
            Guid.NewGuid(), _playTimeManager.Current,
            _playEnhanceEffectUseCase.StrikeAsync, _playEnhanceEffectUseCase.RevealAsync);
        // 공통 타격이 끝난 뒤에만 Left 경로로 전달한다. 초심 공개와 상세 확인은 게임 진행이 맡는다.
        if (response?.Success != true || response.Result is not { IsFinal: true, IsCleared: true })
        {
            return;
        }
        if (runId != null && _runManager.Run?.RunId == runId)
        {
            _runManager.Leave();
        }
    }
}
