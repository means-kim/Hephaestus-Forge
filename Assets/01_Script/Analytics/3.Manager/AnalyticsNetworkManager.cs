using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;

// 게임 요청의 전송 시도와 통신 상태를 이벤트로 남긴다. 분석 전송은 GameRequestManager를 거치지 않으므로 여기로 오지 않는다.
public class AnalyticsNetworkManager
{
    private const string LoadGameRpc = "load_game";

    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly Func<double> _getNowMs;
    private readonly Func<DateTime> _getUtcNow;

    // 요청별로 보낸 횟수. 요청 객체가 사라지면 함께 사라진다.
    private readonly ConditionalWeakTable<RpcRequestDto, StrongBox<int>> _sendCounts = new();

    // 아직 응답을 기다리는 시도
    private readonly HashSet<AnalyticsRequestAttempt> _waiting = new();

    // 입력을 막고 있는 요청의 마지막 시도. 이런 요청은 한 번에 하나뿐이다.
    private AnalyticsRequestAttempt _blocking;
    private double? _blockedAtMs;
    private double? _lostAtMs;

    // getNowMs는 기기 시계를 바꿔도 뒤로 가지 않는 시간이다.
    public AnalyticsNetworkManager(
        AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, RequestStatusManager statusManager,
        Func<double> getNowMs, Func<DateTime> getUtcNow)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _getNowMs = getNowMs;
        _getUtcNow = getUtcNow;
        _consentManager.Changed += Discard;
        statusManager.Changed += UpdateStatus;
    }

    // 서버로 보내기 직전에 부른다. 돌려준 함수는 끝났을 때 (거절 코드, 예외)로 부른다. 참여 중이 아니면 null이다.
    // 다시 보낼 때는 같은 request를 넘긴다.
    public Action<string, Exception> StartAttempt(string rpcName, RpcRequestDto request, bool isBackground)
    {
        // 인증 갱신이나 재시도를 기다리다 이전 세션의 요청이 늦게 시작할 수 있다.
        if (request.SessionId != _consentManager.SessionId)
        {
            return null;
        }

        // 도중에 참여해도 전송 순번이 맞도록 횟수는 항상 센다.
        int index = ++_sendCounts.GetValue(request, _ => new StrongBox<int>()).Value;
        if (!_consentManager.IsCollecting)
        {
            return null;
        }

        var attempt = new AnalyticsRequestAttempt(rpcName, request.RequestId, index, _getUtcNow(), _getNowMs());
        _waiting.Add(attempt);
        if (!isBackground)
        {
            RecordBlocking(null);
            _blocking = attempt;
        }

        bool isSync = rpcName == LoadGameRpc && IsSync(request);
        return (errorCode, exception) => End(attempt, errorCode, exception, rpcName, isSync);
    }

    public void RecordSessionRefreshed()
    {
        _eventManager.Record(AnalyticsEventType.SessionRefreshed, null, null, null);
    }

    private void End(AnalyticsRequestAttempt attempt, string errorCode, Exception exception, string rpcName, bool isSync)
    {
        // 이미 시간 초과로 남겼거나 그사이 참여 상태가 바뀌었다.
        if (!_waiting.Remove(attempt))
        {
            return;
        }

        attempt.End(errorCode, exception, _getNowMs());
        if (attempt != _blocking)
        {
            RecordAttempt(attempt, null);
        }

        if (!attempt.HasResponse)
        {
            return;
        }

        RecordRestored();
        if (errorCode == RpcErrorCode.VersionConflict)
        {
            var data = new AnalyticsEventDataDto { RequestType = rpcName };
            _eventManager.Record(AnalyticsEventType.SaveVersionConflict, null, data, attempt.RequestId);
        }

        bool isAccepted = errorCode == null && exception == null;
        if (isSync && isAccepted)
        {
            _eventManager.Record(AnalyticsEventType.StateResynchronized, null, null, attempt.RequestId);
        }
    }

    private void UpdateStatus(RequestStatus status)
    {
        switch (status)
        {
            case RequestStatus.Waiting:
                _blockedAtMs ??= _getNowMs();
                break;
            case RequestStatus.Failed:
                RecordLost();
                break;
            case RequestStatus.Idle:
                RecordBlocking((long?)(_getNowMs() - _blockedAtMs));
                _blockedAtMs = null;
                break;
        }
    }

    // 다시 보내거나 요청이 끝나면 앞선 시도의 결과가 정해진다.
    private void RecordBlocking(long? inputBlockMs)
    {
        if (_blocking == null)
        {
            return;
        }

        AnalyticsRequestAttempt attempt = _blocking;
        _blocking = null;
        _waiting.Remove(attempt);
        RecordAttempt(attempt, inputBlockMs);
    }

    private void RecordAttempt(AnalyticsRequestAttempt attempt, long? inputBlockMs)
    {
        _eventManager.Record(AnalyticsEventType.NetworkRequest, null, attempt.ToData(inputBlockMs), attempt.RequestId);
    }

    // 자동 재시도까지 모두 응답을 받지 못했을 때만 연결이 끊긴 것으로 본다.
    private void RecordLost()
    {
        bool isUnanswered = _blocking != null && !_blocking.HasResponse;
        if (!isUnanswered || _lostAtMs != null)
        {
            return;
        }

        _lostAtMs = _getNowMs();
        _eventManager.Record(AnalyticsEventType.ConnectionLost, null, null, _blocking.RequestId);
    }

    private void RecordRestored()
    {
        if (_lostAtMs == null)
        {
            return;
        }

        var data = new AnalyticsEventDataDto { DurationMs = (long)(_getNowMs() - _lostAtMs.Value) };
        _lostAtMs = null;
        _eventManager.Record(AnalyticsEventType.ConnectionRestored, null, data, null);
    }

    // 참여 상태나 계정이 바뀌면 그 전에 보낸 요청의 결과를 남기지 않는다.
    private void Discard()
    {
        _waiting.Clear();
        _blocking = null;
        _blockedAtMs = null;
        _lostAtMs = null;
    }

    private static bool IsSync(RpcRequestDto request)
    {
        if (request.Payload.ValueKind != JsonValueKind.Object || !request.Payload.TryGetProperty("mode", out var mode))
        {
            return false;
        }

        return mode.ValueKind == JsonValueKind.String && mode.GetString() == "sync";
    }
}
