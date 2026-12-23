using Cysharp.Threading.Tasks;
using UnityEngine;

// 게임 오버가 정해지면 연출을 재생하고 끝나면 알린다.
public class GameOverBinder : MonoBehaviour
{
    [SerializeField] private GameOverView _gameOverView;

    private PlayGameOverUseCase _playGameOverUseCase;
    private RequestStatusManager _requestStatusManager;

    public void Initialize(PlayGameOverUseCase playGameOverUseCase, RequestStatusManager requestStatusManager)
    {
        _playGameOverUseCase = playGameOverUseCase;
        _requestStatusManager = requestStatusManager;
        _playGameOverUseCase.Requested += PlayAsync;
    }

    private void OnDestroy()
    {
        if (_playGameOverUseCase != null)
        {
            _playGameOverUseCase.Requested -= PlayAsync;
        }
    }

    private async UniTask PlayAsync(int highestLevel)
    {
        var finished = new UniTaskCompletionSource();
        void Finish() => finished.TrySetResult();
        _gameOverView.Finished += Finish;
        try
        {
            _gameOverView.Play(_requestStatusManager, highestLevel);
            await finished.Task.AttachExternalCancellation(destroyCancellationToken);
        }
        finally
        {
            _gameOverView.Finished -= Finish;
        }
    }
}
