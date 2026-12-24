using System;
using Cysharp.Threading.Tasks;

// 제한 시간과 재시도를 적용해 서버 요청을 실행한다.
public class RequestManager
{
    private readonly RequestStatusManager _statusManager;

    public RequestManager(RequestStatusManager statusManager)
    {
        _statusManager = statusManager;
    }

    // 필수 요청. 일시 오류는 자동으로 재시도하고, 끝내 실패하면 진행을 멈추고 플레이어에게 묻는다.
    // attempt는 여러 번 불리므로 매번 같은 요청 ID와 내용을 보내야 한다.
    public async UniTask<T> ExecuteAsync<T>(string rpcName, Func<UniTask<T>> attempt, Action onTimeout = null)
    {
        TimeSpan limit = RequestPolicy.GetLimit(rpcName);
        _statusManager.Begin();
        try
        {
            while (true)
            {
                try
                {
                    return await AttemptAsync(limit, attempt, onTimeout);
                }
                catch (RequestFailedException exception)
                {
                    if (!await _statusManager.AskRetryAsync())
                    {
                        throw new RequestAbandonedException(exception);
                    }
                }
            }
        }
        finally
        {
            _statusManager.End();
        }
    }

    // 로그인처럼 다시 보내기를 플레이어가 직접 정하는 요청. 한 번만 보낸다.
    public async UniTask<T> ExecuteOnceAsync<T>(TimeSpan limit, Func<UniTask<T>> attempt)
    {
        _statusManager.Begin();
        try
        {
            return await LimitAsync(limit, attempt);
        }
        finally
        {
            _statusManager.End();
        }
    }

    // 시간이 지나면 기다리기만 멈춘다. 보낸 요청은 서버에서 처리될 수 있다.
    public static async UniTask<T> LimitAsync<T>(TimeSpan limit, Func<UniTask<T>> attempt, Action onTimeout = null)
    {
        try
        {
            return await attempt().Timeout(limit, DelayType.Realtime);
        }
        catch (TimeoutException exception)
        {
            onTimeout?.Invoke();
            throw new RequestFailedException(RequestFailure.Transient, exception);
        }
    }

    private static async UniTask<T> AttemptAsync<T>(TimeSpan limit, Func<UniTask<T>> attempt, Action onTimeout)
    {
        foreach (TimeSpan delay in RequestPolicy.RetryDelays)
        {
            try
            {
                return await LimitAsync(limit, attempt, onTimeout);
            }
            catch (RequestFailedException exception) when (exception.Failure == RequestFailure.Transient)
            {
                await UniTask.Delay(delay, DelayType.Realtime);
            }
        }

        return await LimitAsync(limit, attempt, onTimeout);
    }
}
