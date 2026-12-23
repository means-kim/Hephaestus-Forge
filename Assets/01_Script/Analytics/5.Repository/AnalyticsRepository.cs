using System;
using Cysharp.Threading.Tasks;

// 분석 참여 설정과 이벤트를 서버에 저장한다.
public class AnalyticsRepository
{
    private readonly GameRpcRepository _gameRpcRepository;
    private readonly AuthManager _authManager;

    public AnalyticsRepository(GameRpcRepository gameRpcRepository, AuthManager authManager)
    {
        _gameRpcRepository = gameRpcRepository;
        _authManager = authManager;
    }

    public virtual UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request, Func<bool> canSend)
    {
        return CallAsync<AnalyticsPreferenceDto>("update_analytics_participation", request, canSend);
    }

    public virtual UniTask<RpcResponseDto<AnalyticsReceiptDto>> SubmitEventsAsync(RpcRequestDto request, Func<bool> canSend)
    {
        return CallAsync<AnalyticsReceiptDto>("submit_events", request, canSend);
    }

    private UniTask<RpcResponseDto<TResult>> CallAsync<TResult>(string rpcName, RpcRequestDto request, Func<bool> canSend)
    {
        // 인증 갱신을 기다리거나 401 뒤 재호출하는 사이에 계정이나 참여 선택이 바뀔 수 있다.
        return _authManager.CallWithSessionAsync(AttemptAsync);

        async UniTask<RpcResponseDto<TResult>> AttemptAsync()
        {
            if (!canSend())
            {
                return null;
            }

            try
            {
                return await _gameRpcRepository.CallAsync<TResult>(rpcName, request);
            }
            catch (RequestFailedException) when (!canSend())
            {
                // 이전 계정의 늦은 401 때문에 새 계정의 인증을 갱신하지 않는다.
                return null;
            }
        }
    }
}
