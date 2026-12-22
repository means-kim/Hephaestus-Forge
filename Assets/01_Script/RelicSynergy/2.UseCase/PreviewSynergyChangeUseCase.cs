using Cysharp.Threading.Tasks;

public class PreviewSynergyChangeUseCase
{
    private readonly SynergyManager _manager;

    public PreviewSynergyChangeUseCase(SynergyManager manager)
    {
        _manager = manager;
    }

    public UniTask<SynergyPreview> ExecuteAsync(string incoming, string outgoing = null)
    {
        return UniTask.FromResult(_manager.Preview(incoming, outgoing));
    }
}
