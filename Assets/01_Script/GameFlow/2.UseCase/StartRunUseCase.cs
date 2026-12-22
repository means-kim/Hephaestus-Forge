using Cysharp.Threading.Tasks;

// 새 회차를 시작한다. 진행 중인 회차를 교체할 때는 확인을 받은 뒤 부른다.
public class StartRunUseCase
{
    private readonly RunManager _runManager;

    public StartRunUseCase(RunManager runManager)
    {
        _runManager = runManager;
    }

    public UniTask ExecuteAsync()
    {
        return _runManager.StartAsync();
    }
}
