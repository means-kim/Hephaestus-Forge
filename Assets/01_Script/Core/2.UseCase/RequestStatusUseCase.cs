using System;

// 서버 요청 상태를 화면에 알리고 최종 실패 때의 선택을 전달한다.
public class RequestStatusUseCase
{
    private readonly RequestStatusManager _statusManager;

    public RequestStatusUseCase(RequestStatusManager statusManager)
    {
        _statusManager = statusManager;
    }

    public event Action<RequestStatus> Changed
    {
        add => _statusManager.Changed += value;
        remove => _statusManager.Changed -= value;
    }

    public void Retry()
    {
        _statusManager.ChooseRetry(true);
    }

    public void ReturnToTitle()
    {
        _statusManager.ChooseRetry(false);
    }
}
