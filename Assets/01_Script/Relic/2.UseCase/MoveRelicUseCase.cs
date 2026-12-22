using Cysharp.Threading.Tasks;

public class MoveRelicUseCase
{
    private readonly RelicManager _manager;

    public MoveRelicUseCase(RelicManager manager)
    {
        _manager = manager;
    }

    public UniTask<RpcResponseDto<MoveRelicResponseDto>> ExecuteAsync(int from, int to)
    {
        return _manager.MoveAsync(from, to);
    }
}
