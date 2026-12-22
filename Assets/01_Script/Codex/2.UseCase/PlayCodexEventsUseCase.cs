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

        return _manager.PlayAsync(events.Deserialize<CodexEventDto[]>(), _show);
    }
}
