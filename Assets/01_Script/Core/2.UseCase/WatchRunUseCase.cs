using System;

// 회차에 들어가고 나올 때 타이틀과 결과 화면 중 무엇을 열지 정할 수 있게 한다.
public class WatchRunUseCase
{
    private readonly RunManager _runManager;
    private readonly RunResultManager _runResultManager;
    private readonly AuthManager _authManager;

    public WatchRunUseCase(
        RunManager runManager, RunResultManager runResultManager, AuthManager authManager,
        GameRequestManager gameRequestManager)
    {
        _runManager = runManager;
        _runResultManager = runResultManager;
        _authManager = authManager;
        gameRequestManager.Interrupted += CheckSession;
    }

    // 새 회차나 이어하기, 다시 도전으로 회차에 들어갔다.
    public event Action Entered
    {
        add => _runManager.Entered += value;
        remove => _runManager.Entered -= value;
    }

    // 결과나 엔딩을 보는 동안 로그인이 풀렸다. 회차 중이면 회차에서 나왔다는 알림이 대신한다.
    public event Action SessionLost;

    // 확인하지 않은 결과가 있다. 엔딩과 크레딧도 포함한다.
    public bool HasResult => _runResultManager.Current != null;

    public bool IsEnding => _runResultManager.Current?.CanChoose == false;

    // 로그아웃하면 다음 계정에 보이지 않게 닫는다. 서버에는 확인하지 않은 채로 남는다.
    public void CloseResult()
    {
        _runResultManager.Restore(null);
    }

    private void CheckSession()
    {
        bool isSignedOut = _authManager.Player == null;
        if (isSignedOut && HasResult)
        {
            // 로그아웃 응답을 기다리는 동안 엔딩 음악이 타이틀 음악과 겹치지 않게 먼저 닫는다.
            CloseResult();
            SessionLost?.Invoke();
        }
    }
}
