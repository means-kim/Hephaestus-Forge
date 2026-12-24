using Cysharp.Threading.Tasks;

// 강화의 타격이 시작될 때 공통 게임필을 한 번 요청하고, 회차에 들어가고 나올 때 기록을 새로 시작한다.
public class WatchGameFeelUseCase
{
    private readonly GameFeelUseCase _gameFeelUseCase;
    private readonly RunManager _runManager;
    private int _highestLevel;

    public WatchGameFeelUseCase(
        GameFeelUseCase gameFeelUseCase, PlayEnhanceEffectUseCase playEnhanceEffectUseCase,
        RunManager runManager, RunStateManager runStateManager)
    {
        _gameFeelUseCase = gameFeelUseCase;
        _runManager = runManager;
        _runManager.Entered += () => _gameFeelUseCase.BeginRun(_runManager.Run.RunId);
        _runManager.Left += _gameFeelUseCase.EndRun;
        runStateManager.Restored += _ => _highestLevel = runStateManager.HighestLevel;
        playEnhanceEffectUseCase.StrikeRequested += Play;
        playEnhanceEffectUseCase.Cancelled += _gameFeelUseCase.Cancel;
    }

    private void Play(EnhancePresentationPlan plan)
    {
        // 같은 응답이 다시 와도 서버가 확정한 요청 ID로 한 번만 재생한다.
        GameFeelInput input = EnhanceFeelInput.Create(
            plan, _runManager.Run?.RunId, plan.RequestId, _highestLevel);
        _highestLevel = input.Highest;
        _gameFeelUseCase.PlayAsync(input).Forget();
    }
}
