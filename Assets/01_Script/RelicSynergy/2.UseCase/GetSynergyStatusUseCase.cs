using Cysharp.Threading.Tasks;

public class GetSynergyStatusUseCase
{
    private readonly SynergyManager _manager;

    public GetSynergyStatusUseCase(SynergyManager manager)
    {
        _manager = manager;
    }

    public UniTask<SynergyStatus[]> ExecuteAsync()
    {
        return UniTask.FromResult(_manager.GetStatus());
    }
}
