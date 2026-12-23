using Cysharp.Threading.Tasks;

// 강화로 등록되거나 완성된 도감을 강화 연출이 끝난 뒤에 보여 준다. 구매로 등록된 것은 상점이 보여 준다.
public class WatchCodexUseCase
{
    private readonly PlayCodexEventsUseCase _playCodexEventsUseCase;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly RunManager _runManager;

    public WatchCodexUseCase(
        PlayCodexEventsUseCase playCodexEventsUseCase, RequestStatusManager requestStatusManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase, RunManager runManager)
    {
        _playCodexEventsUseCase = playCodexEventsUseCase;
        _requestStatusManager = requestStatusManager;
        _runManager = runManager;
        playEnhanceEffectUseCase.ResultRequested += plan => PlayAsync(plan.Result).Forget();
    }

    private async UniTask PlayAsync(EnhanceResultDto result)
    {
        if (result.CodexEvents == null || result.CodexEvents.Length == 0)
        {
            return;
        }

        string runId = _runManager.Run?.RunId;
        // 최종 성공은 회차를 떠나기 전에 바로 넘겨, 엔딩의 상세 확인까지 미루게 한다.
        if (!result.IsCleared)
        {
            await UniTask.WaitWhile(() => _requestStatusManager.IsInputLocked);
        }

        await _playCodexEventsUseCase.AfterEnhanceAsync(runId, result);
    }
}
