using System;
using Cysharp.Threading.Tasks;

// 강화로 등록되거나 완성된 도감을 강화 연출이 끝난 뒤에 보여 준다. 구매로 등록된 것은 상점이 보여 준다.
public class WatchCodexUseCase
{
    private readonly CodexManager _codexManager;
    private readonly RequestStatusManager _requestStatusManager;
    private readonly Func<CodexPresentation, UniTask> _show;

    public WatchCodexUseCase(
        CodexManager codexManager, RequestStatusManager requestStatusManager,
        PlayEnhanceEffectUseCase playEnhanceEffectUseCase, Func<CodexPresentation, UniTask> show)
    {
        _codexManager = codexManager;
        _requestStatusManager = requestStatusManager;
        _show = show;
        playEnhanceEffectUseCase.ResultRequested += plan => PlayAsync(plan.Result.CodexEvents).Forget();
    }

    public async UniTask PlayAsync(CodexEventDto[] events)
    {
        if (events == null || events.Length == 0)
        {
            return;
        }

        await UniTask.WaitWhile(() => _requestStatusManager.IsInputLocked);
        await _codexManager.PlayAsync(events, _show);
    }
}
