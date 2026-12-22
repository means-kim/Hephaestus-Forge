using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// 서버 요청의 진행 상태를 관리한다. 요청 중에는 입력을 잠근다.
public class RequestStatusManager
{
    private UniTaskCompletionSource<bool> _retryChoice;
    private readonly HashSet<InputLock> _locks = new();
    private int _waitId;

    public event Action<RequestStatus> Changed;

    public RequestStatus Status { get; private set; }

    public bool IsInputLocked => IsRequesting || _locks.Count > 0;

    private bool IsRequesting => Status != RequestStatus.Idle;

    public void Begin()
    {
        // 대기 중인 입력은 예약하지 않는다. 호출하는 쪽에서 먼저 IsInputLocked를 확인해야 한다.
        if (IsRequesting)
        {
            throw new InvalidOperationException("이미 처리 중인 요청이 있습니다.");
        }

        Wait();
    }

    // 요청이 끝난 뒤의 연출 중에도 다른 입력을 막는다. 끝나면 받은 토큰을 Dispose한다.
    public IDisposable LockInput()
    {
        var inputLock = new InputLock(this);
        _locks.Add(inputLock);
        return inputLock;
    }

    public void End()
    {
        Set(RequestStatus.Idle);
    }

    // 다시 시도하면 true, 타이틀로 돌아가면 false다.
    public async UniTask<bool> AskRetryAsync()
    {
        _retryChoice = new UniTaskCompletionSource<bool>();
        Set(RequestStatus.Failed);
        bool isRetry = await _retryChoice.Task;
        if (isRetry)
        {
            Wait();
        }

        return isRetry;
    }

    public void ChooseRetry(bool isRetry)
    {
        _retryChoice?.TrySetResult(isRetry);
    }

    private void Wait()
    {
        _waitId++;
        Set(RequestStatus.Waiting);
        NoticeDelayAsync(_waitId).Forget();
    }

    private async UniTaskVoid NoticeDelayAsync(int waitId)
    {
        await UniTask.Delay(RequestPolicy.DelayNotice, DelayType.Realtime);
        bool isSameWait = waitId == _waitId;
        if (isSameWait && Status == RequestStatus.Waiting)
        {
            Set(RequestStatus.Delayed);
        }
    }

    private void Set(RequestStatus status)
    {
        Status = status;
        Changed?.Invoke(status);
    }

    private class InputLock : IDisposable
    {
        private readonly RequestStatusManager _owner;

        public InputLock(RequestStatusManager owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            _owner._locks.Remove(this);
        }
    }
}
