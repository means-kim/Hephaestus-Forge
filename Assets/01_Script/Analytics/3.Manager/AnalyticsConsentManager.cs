using System;
using Cysharp.Threading.Tasks;

// 로그인한 계정의 분석 참여 상태를 관리한다.
public class AnalyticsConsentManager
{
    private const string RpcName = "update_analytics_participation";

    private readonly AnalyticsRepository _repository;
    private readonly AnalyticsRequestManager _requestManager;
    private readonly Func<PlayerStateDto> _getPlayer;
    private string _sessionId;
    private int _sequence;

    public AnalyticsConsentManager(
        AnalyticsRepository repository, AnalyticsRequestManager requestManager, Func<PlayerStateDto> getPlayer)
    {
        _repository = repository;
        _requestManager = requestManager;
        _getPlayer = getPlayer;
    }

    public event Action Changed;

    public AnalyticsParticipation Status { get; private set; }

    // 로그인이 유지되고 서버가 참여를 확인했을 때만 이벤트를 만들고 보낸다.
    public bool IsCollecting => Status == AnalyticsParticipation.Accepted && IsSignedIn;

    private bool IsSignedIn => _sessionId != null && _getPlayer()?.SessionId == _sessionId;

    // 로그인 직후 서버에 저장된 선택을 읽는다.
    public void SignIn()
    {
        PlayerStateDto player = _getPlayer();
        _sessionId = player.SessionId;
        _sequence = 0;
        SetStatus(AnalyticsPreference.Parse(player.Analytics));
    }

    public void SignOut()
    {
        _sessionId = null;
        SetStatus(AnalyticsParticipation.Pending);
    }

    // 서버에 저장했으면 true다. 거절과 철회는 응답을 기다리지 않고 바로 적용하고, 저장하지 못해도 되돌리지 않는다.
    public async UniTask<bool> ChooseAsync(bool isAccepted)
    {
        if (!IsSignedIn)
        {
            return false;
        }

        if (!isAccepted)
        {
            SetStatus(AnalyticsParticipation.Declined);
        }

        string sessionId = _sessionId;
        int sequence = ++_sequence;
        bool IsLatest() => IsSignedIn && (sessionId, sequence) == (_sessionId, _sequence);
        RpcRequestDto request = CreateRequest(isAccepted, sequence);
        RpcResponseDto<AnalyticsPreferenceDto> response = await _requestManager.SendAsync(
            RequestPolicy.GetLimit(RpcName), () => _repository.SaveParticipationAsync(request), IsLatest);
        // 기다리는 동안 다시 골랐거나 계정이 바뀌었으면 이 응답은 쓰지 않는다.
        bool hasResponse = response != null && IsLatest();
        if (!hasResponse || !response.Success)
        {
            return false;
        }

        SetStatus(AnalyticsPreference.Parse(response.Result));
        return true;
    }

    private RpcRequestDto CreateRequest(bool isAccepted, int sequence)
    {
        var payload = new AnalyticsParticipationRequestDto
        {
            Status = AnalyticsPreference.ToStatus(isAccepted),
            NoticeVersion = AnalyticsPreference.NoticeVersion,
            Sequence = sequence
        };
        return new RpcRequestDto(Guid.NewGuid().ToString(), null, _sessionId, null, payload);
    }

    private void SetStatus(AnalyticsParticipation status)
    {
        if (Status == status)
        {
            return;
        }

        Status = status;
        Changed?.Invoke();
    }
}
