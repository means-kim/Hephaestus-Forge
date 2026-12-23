using Cysharp.Threading.Tasks;

// 타이틀에 표시할 저장 정보를 확인한다.
public class CheckRunUseCase
{
    private readonly RunManager _runManager;
    private readonly RunResultChoiceManager _choices;

    public CheckRunUseCase(RunManager runManager, RunResultChoiceManager choices = null)
    {
        _runManager = runManager;
        _choices = choices;
    }

    public async UniTask<RunEntryDto> ExecuteAsync()
    {
        var entry = await _runManager.CheckAsync();
        _choices?.RestoreCheck(entry);
        return entry;
    }
}
