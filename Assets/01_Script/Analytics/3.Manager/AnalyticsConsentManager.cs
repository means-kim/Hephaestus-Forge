using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

// 로그인한 계정의 분석 참여 상태를 관리한다.
public class AnalyticsConsentManager
{
    private const string RpcName = "update_analytics_participation";

    private readonly AnalyticsRepository _repository;
    private readonly AnalyticsRequestManager _requestManager;
    private readonly Func<PlayerStateDto> _getPlayer;

    // 거절했지만 아직 서버에 저장하지 못한 계정. 실행 중에만 기억하고 어디에도 보내지 않는다.
    private readonly HashSet<string> _unsavedDeclines = new();
    private string _loginId;
    private int _sequence;

    public AnalyticsConsentManager(
        AnalyticsRepository repository, AnalyticsRequestManager requestManager, Func<PlayerStateDto> getPlayer)
    {
        _repository = repository;
        _requestManager = requestManager;
        _getPlayer = getPlayer;
    }

    public event Action Changed;

    // 참여 상태가 그대로여도 최신 저장 결과는 다시 연 설정창에 알려야 한다.
    // Changed를 다시 보내면 수집 중인 대기열이 비워진다.
    public event Action<bool> SaveCompleted;

    public AnalyticsParticipation Status { get; private set; }

    // 로그인이 유지되고 서버가 참여를 확인했을 때만 이벤트를 만들고 보낸다.
    public bool IsCollecting => Status == AnalyticsParticipation.Accepted && IsSignedIn;

    public string SessionId { get; private set; }

    // 이번 로그인에서 마지막으로 저장한 선택의 순번. 아직 고르지 않았으면 0이다.
    public int SavedSequence { get; private set; }

    public bool DeclineSaveFailed { get; private set; }

    private bool IsSignedIn => SessionId != null && _getPlayer()?.SessionId == SessionId;

    // 로그인 직후 서버에 저장된 선택을 읽는다.
    public void SignIn()
    {
        // 같은 상태의 다른 계정으로 바뀌어도 이전 계정의 이벤트를 버리게 한다.
        SignOut();
        PlayerStateDto player = _getPlayer();
        SessionId = player.SessionId;
        _loginId = player.Profile.LoginId;
        // 서버에는 아직 참여로 남아 있으므로 그 값을 쓰지 않고 거절을 다시 보낸다.
        if (_unsavedDeclines.Contains(_loginId))
        {
            ChooseAsync(false).Forget();
            return;
        }

        SetStatus(AnalyticsPreference.Parse(player.Analytics));
    }

    public void SignOut()
    {
        SessionId = null;
        _sequence = 0;
        SavedSequence = 0;
        DeclineSaveFailed = false;
        Reset();
    }

    // 서버가 참여를 인정하지 않으면 다시 고르거나 로그인할 때까지 수집하지 않는다.
    public void Reset()
    {
        SetStatus(AnalyticsParticipation.Pending);
    }

    // 서버에 저장했으면 true다. 거절과 철회는 응답을 기다리지 않고 바로 적용하고, 저장하지 못해도 되돌리지 않는다.
    public async UniTask<bool> ChooseAsync(bool isAccepted)
    {
        if (!IsSignedIn)
        {
            return false;
        }

        // 이미 참여 중이면 다시 저장할 것이 없다.
        if (isAccepted && Status == AnalyticsParticipation.Accepted)
        {
            return true;
        }

        string loginId = _loginId;
        if (!isAccepted)
        {
            _unsavedDeclines.Add(loginId);
            SetStatus(AnalyticsParticipation.Declined);
        }

        string sessionId = SessionId;
        int sequence = ++_sequence;
        bool IsLatest() => IsSignedIn && (sessionId, sequence) == (SessionId, _sequence);
        RpcRequestDto request = CreateRequest(isAccepted, sequence);
        RpcResponseDto<AnalyticsPreferenceDto> response = await _requestManager.SendAsync(
            RequestPolicy.GetLimit(RpcName), () => _repository.SaveParticipationAsync(request, IsLatest), IsLatest);
        // 기다리는 동안 다시 골랐거나 계정이 바뀌었으면 이 응답은 쓰지 않는다.
        if (!IsLatest())
        {
            return false;
        }

        // 서버가 이전 선택을 돌려줄 수도 있다. 재참여가 확인되기 전에는 미저장 철회를 유지한다.
        AnalyticsParticipation saved = AnalyticsPreference.Parse(response?.Result);
        AnalyticsParticipation expected = isAccepted ? AnalyticsParticipation.Accepted : AnalyticsParticipation.Declined;
        if (response?.Success != true || saved != expected)
        {
            DeclineSaveFailed = _unsavedDeclines.Contains(loginId);
            SaveCompleted?.Invoke(false);
            return false;
        }

        DeclineSaveFailed = false;
        _unsavedDeclines.Remove(loginId);
        SavedSequence = sequence;
        SetStatus(saved);
        SaveCompleted?.Invoke(true);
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
        return new RpcRequestDto(Guid.NewGuid().ToString(), null, SessionId, null, payload);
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
