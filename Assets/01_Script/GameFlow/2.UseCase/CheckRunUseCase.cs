using Cysharp.Threading.Tasks;

// 타이틀에 표시할 저장 정보를 확인한다.
public class CheckRunUseCase
{
    private readonly RunManager _runManager;

    public CheckRunUseCase(RunManager runManager)
    {
        _runManager = runManager;
    }

    public UniTask<RunEntryDto> ExecuteAsync()
    {
        return _runManager.CheckAsync();
    }
}
