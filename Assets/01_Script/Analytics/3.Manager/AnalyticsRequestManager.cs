using System;
using Cysharp.Threading.Tasks;

// 분석 요청을 게임 입력을 막지 않고 보낸다. 끝내 실패해도 게임을 멈추거나 로그아웃하지 않는다.
public class AnalyticsRequestManager
{
    private readonly Func<TimeSpan, UniTask> _delay;

    public AnalyticsRequestManager(Func<TimeSpan, UniTask> delay)
    {
        _delay = delay;
    }

    // attempt는 여러 번 불리므로 매번 같은 요청을 보내야 한다. 응답을 받지 못했거나 canSend가 거짓이 되면 null이다.
    public async UniTask<RpcResponseDto<T>> SendAsync<T>(
        TimeSpan limit, Func<UniTask<RpcResponseDto<T>>> attempt, Func<bool> canSend)
    {
        int retries = 0;
        while (canSend())
        {
            try
            {
                return await RequestManager.LimitAsync(limit, attempt);
            }
            catch (RequestFailedException exception)
            {
                // 다시 보내도 같은 결과이므로 형식 오류처럼 확정 거절로 본다. 붙들고 있으면 뒤의 묶음을 보내지 못한다.
                if (exception.Failure == RequestFailure.Unexpected)
                {
                    return new RpcResponseDto<T> { Success = false, ErrorCode = RpcErrorCode.InvalidRequest };
                }

                bool isTransient = exception.Failure == RequestFailure.Transient;
                if (!isTransient || retries == RequestPolicy.RetryDelays.Count)
                {
                    return null;
                }
            }
            catch (AuthFailureException)
            {
                // 세션이 끝난 것은 다음 게임 요청이 알린다.
                return null;
            }

            await DelayAsync(retries);
            retries++;
        }

        return null;
    }

    // 지금까지 다시 보낸 횟수에 맞춰 기다린다.
    public UniTask DelayAsync(int retries)
    {
        return _delay(RequestPolicy.RetryDelays[retries]);
    }
}
