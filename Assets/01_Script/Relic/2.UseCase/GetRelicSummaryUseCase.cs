using Cysharp.Threading.Tasks;

public class GetRelicSummaryUseCase
{
    private readonly RelicManager _manager;

    public GetRelicSummaryUseCase(RelicManager manager)
    {
        _manager = manager;
    }

    public UniTask<RelicStatSummary> ExecuteAsync(int combo)
    {
        return UniTask.FromResult(_manager.GetSlots().Summary(combo));
    }
}
