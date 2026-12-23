using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class PlayCodexEventsUseCase
{
    private readonly CodexManager _manager;
    private readonly Func<CodexPresentation, UniTask> _show;

    public PlayCodexEventsUseCase(CodexManager manager, Func<CodexPresentation, UniTask> show)
    {
        _manager = manager;
        _show = show;
    }

    public UniTask ExecuteAsync(JsonElement events)
    {
        if (events.ValueKind != JsonValueKind.Array || events.GetArrayLength() == 0)
        {
            return UniTask.CompletedTask;
        }

        return _manager.AfterPurchaseAsync(events.Deserialize<CodexEventDto[]>(), _show);
    }

    // 강화 연출(파괴 시 축복 포함)이 끝난 뒤 호출한다. 초심은 상세 확인까지 보류한다.
    public UniTask AfterEnhanceAsync(string runId, EnhanceResultDto result) =>
        _manager.AfterEnhanceAsync(runId, result, _show);

    // FLW-55는 이 작업이 끝난 뒤 본편을 시작한다.
    public UniTask AfterDetailAsync(string runId) => _manager.AfterDetailAsync(runId, _show);
}
