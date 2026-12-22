using Cysharp.Threading.Tasks;

public class GetRelicReplacePreviewUseCase
{
    private readonly RelicManager _manager;

    public GetRelicReplacePreviewUseCase(RelicManager manager)
    {
        _manager = manager;
    }

    public UniTask<RelicMovePreview> ExecuteAsync(int slot, int relicNumber, int combo)
    {
        return UniTask.FromResult(_manager.GetSlots().Replace(slot, _manager.GetRelic(relicNumber), combo));
    }
}
