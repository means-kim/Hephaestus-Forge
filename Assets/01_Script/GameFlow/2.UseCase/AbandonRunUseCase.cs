using Cysharp.Threading.Tasks;

// 회생 안내에서 회차를 포기한다. 확인을 받은 뒤 부른다.
public class AbandonRunUseCase
{
    private readonly GameFlowManager _gameFlowManager;
    private readonly PlayTimeManager _playTimeManager;

    public AbandonRunUseCase(GameFlowManager gameFlowManager, PlayTimeManager playTimeManager)
    {
        _gameFlowManager = gameFlowManager;
        _playTimeManager = playTimeManager;
    }

    // 회생 안내가 아니거나 저장하지 못했으면 false다.
    public UniTask<bool> ExecuteAsync()
    {
        return _gameFlowManager.AbandonAsync(_playTimeManager.Current);
    }
}
