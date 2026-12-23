using Cysharp.Threading.Tasks;

// 분석 참여 설정을 서버에 저장한다.
public class AnalyticsRepository
{
    private readonly GameRpcRepository _gameRpcRepository;
    private readonly AuthManager _authManager;

    public AnalyticsRepository(GameRpcRepository gameRpcRepository, AuthManager authManager)
    {
        _gameRpcRepository = gameRpcRepository;
        _authManager = authManager;
    }

    public virtual UniTask<RpcResponseDto<AnalyticsPreferenceDto>> SaveParticipationAsync(RpcRequestDto request)
    {
        return _authManager.CallWithSessionAsync(() =>
            _gameRpcRepository.CallAsync<AnalyticsPreferenceDto>("update_analytics_participation", request));
    }
}
