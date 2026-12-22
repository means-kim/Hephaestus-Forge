using Cysharp.Threading.Tasks;

public class GetRelicMovePreviewUseCase
{
    private readonly RelicManager _manager;

    public GetRelicMovePreviewUseCase(RelicManager manager)
    {
        _manager = manager;
    }

    public UniTask<RelicMovePreview> ExecuteAsync(int from, int to, int combo)
    {
        return UniTask.FromResult(_manager.GetSlots().Move(from, to, combo));
    }
}
