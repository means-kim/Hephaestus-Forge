using Cysharp.Threading.Tasks;

// 저장된 회차를 이어한다.
public class ContinueRunUseCase
{
    private readonly RunManager _runManager;

    public ContinueRunUseCase(RunManager runManager)
    {
        _runManager = runManager;
    }

    public UniTask ExecuteAsync()
    {
        return _runManager.ResumeAsync();
    }
}
