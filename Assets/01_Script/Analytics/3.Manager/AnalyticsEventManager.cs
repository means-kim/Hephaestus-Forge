using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;

// 참여가 확인된 동안 클라이언트 이벤트를 모아 30건씩 보낸다. 이 전송 자체는 이벤트로 남기지 않는다.
public class AnalyticsEventManager
{
    private const string RpcName = "submit_events";

    private readonly AnalyticsRepository _repository;
    private readonly AnalyticsRequestManager _requestManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly Func<AnalyticsRunContext> _getRun;
    private readonly Func<DateTime> _getUtcNow;
    private readonly AnalyticsQueue _queue = new();
    private long _eventSequence;
    private bool _isSending;
    private int _sendingGeneration;
    private bool _sendsRest;

    // 결과를 모르는 요청. 다음에 보낼 때 같은 ID와 내용으로 먼저 보낸다.
    private RpcRequestDto _unknownRequest;

    // 전송에 끝내 실패한 뒤 다시 시도할 때까지 더 모을 이벤트 수
    private int _coolingCount;

    // 대기열을 버릴 때마다 커진다. 그 전에 보낸 묶음의 응답을 구분한다.
    private int _generation;

    // getRun은 회차 밖이면 null을 돌려준다.
    public AnalyticsEventManager(
        AnalyticsRepository repository, AnalyticsRequestManager requestManager, AnalyticsConsentManager consentManager,
        Func<AnalyticsRunContext> getRun, Func<DateTime> getUtcNow)
    {
        _repository = repository;
        _requestManager = requestManager;
        _consentManager = consentManager;
        _getRun = getRun;
        _getUtcNow = getUtcNow;
        _consentManager.Changed += Discard;
    }

    public int WaitingCount => _queue.Count;

    internal event Action Discarded;
    internal event Action ReturningToTitle;

    // 다음 프레임 전에 로그아웃해도 화면 체류가 빠지지 않도록 잔여 전송 전에 닫는다.
    public void ReturnToTitle()
    {
        ReturningToTitle?.Invoke();
        Record(AnalyticsEventType.ReturnTitle, null, null, null);
    }

    // 마지막으로 남긴 플레이어의 행동. 통신과 오류 기록은 행동이 아니다.
    public string LastAction { get; private set; }

    // 참여 중이 아니면 아무것도 만들지 않는다.
    public void Record(string eventType, string contentId, AnalyticsEventDataDto data, string requestId)
    {
        if (!_consentManager.IsCollecting)
        {
            return;
        }

        // 재도전은 새 회차를 시작한 다음 이전 결과창을 닫는다. 결과창은 열고 닫을 때 모두 회차 밖이다.
        bool isResultScreen = contentId == "run_result" &&
            (eventType == AnalyticsEventType.ScreenOpen || eventType == AnalyticsEventType.ScreenClose);
        AnalyticsRunContext run = isResultScreen ? null : _getRun();
        _queue.Add(new AnalyticsEventDto
        {
            EventId = Guid.NewGuid().ToString(),
            EventType = eventType,
            EventSequence = ++_eventSequence,
            OccurredAt = AnalyticsTime.ToText(_getUtcNow()),
            RunId = run?.RunId,
            ElapsedMs = run?.PlayTime.ElapsedMs,
            ActiveMs = run?.PlayTime.ActiveMs,
            ContentId = contentId,
            RequestId = requestId,
            Data = data
        });
        LastAction = AnalyticsEventType.IsAction(eventType) ? eventType : LastAction;
        _coolingCount = Math.Max(0, _coolingCount - 1);
        if (_coolingCount == 0)
        {
            SendAsync().Forget();
        }
    }

    // 30건이 되지 않아도 남은 이벤트를 모두 보낸다. 실패해도 예외를 던지지 않는다.
    public UniTask FlushAsync()
    {
        _sendsRest = true;
        return SendAsync();
    }

    private async UniTask SendAsync()
    {
        // 이전 참여의 응답이 늦어도 새 참여의 잔여 전송은 화면을 떠나기 전에 시작한다.
        if (_isSending && (!_sendsRest || _sendingGeneration == _generation || !HasWork()))
        {
            return;
        }

        _isSending = true;
        int owner = _sendingGeneration = _generation;
        try
        {
            int retries = 0;
            while (owner == _sendingGeneration && HasWork())
            {
                owner = _sendingGeneration = _generation;
                await SendBatchAsync(owner);
                if (owner != _sendingGeneration)
                {
                    return;
                }

                if (owner != _generation || !_queue.HasRetry)
                {
                    retries = 0;
                }

                // 응답을 받지 못했으면 이미 여러 번 다시 보낸 뒤다. 일시 실패로 돌아온 이벤트는 간격을 두고 다시 보낸다.
                bool isExhausted = _queue.HasRetry && retries == RequestPolicy.RetryDelays.Count;
                if (_unknownRequest != null || isExhausted)
                {
                    _coolingCount = AnalyticsQueue.BatchSize;
                    return;
                }

                if (_queue.HasRetry)
                {
                    await _requestManager.DelayAsync(retries);
                    retries = owner == _generation ? retries + 1 : 0;
                }
            }
        }
        finally
        {
            // 새 전송이 시작됐으면 이전 응답이 새 전송의 상태를 지우지 않는다.
            if (owner == _sendingGeneration)
            {
                _isSending = false;
                _sendsRest = false;
            }
        }
    }

    private bool HasWork()
    {
        if (!_consentManager.IsCollecting)
        {
            return false;
        }

        bool hasUnfinished = _unknownRequest != null || _queue.HasRetry;
        bool hasRest = _sendsRest && _queue.HasWaiting;
        return hasUnfinished || hasRest || _queue.HasFullBatch;
    }

    private async UniTask SendBatchAsync(int generation)
    {
        _unknownRequest ??= CreateRequest(_queue.TakeBatch());
        RpcRequestDto request = _unknownRequest;
        bool CanSend() => request == _unknownRequest && _consentManager.IsCollecting;
        RpcResponseDto<AnalyticsReceiptDto> response = await _requestManager.SendAsync(
            RequestPolicy.GetLimit(RpcName), () => _repository.SubmitEventsAsync(request, CanSend), CanSend);
        // 보내는 동안 철회하거나 계정이 바뀌었으면 이미 버린 묶음이다. 응답을 받지 못한 묶음은 그대로 둔다.
        if (generation != _generation || response == null)
        {
            return;
        }

        _unknownRequest = null;
        if (response.Success)
        {
            _queue.Complete(GetRetryIds(response.Result));
            return;
        }

        // 묶음의 형식이 잘못됐으면 다시 보내도 같다.
        _queue.Complete(Array.Empty<string>());
        if (response.ErrorCode != RpcErrorCode.InvalidRequest)
        {
            // 서버가 참여나 세션을 인정하지 않으면 수집을 멈춘다. 대기열은 Changed를 받아 버린다.
            _consentManager.Reset();
        }
    }

    private RpcRequestDto CreateRequest(IReadOnlyList<AnalyticsEventDto> events)
    {
        var payload = new AnalyticsBatchDto { ParticipationSequence = _consentManager.SavedSequence, Events = events };
        return new RpcRequestDto(Guid.NewGuid().ToString(), null, _consentManager.SessionId, null, payload);
    }

    // 처리 결과가 비어 있으면 해석할 수 없는 응답이다. 다시 보내도 같으므로 그 묶음을 끝낸다.
    private static ICollection<string> GetRetryIds(AnalyticsReceiptDto receipt)
    {
        if (receipt?.Events == null)
        {
            return Array.Empty<string>();
        }

        // 누락된 결과는 일시 실패로 추정하지 않는다. 같은 ID의 확정 결과는 순서와 무관하게 우선한다.
        var retryIds = receipt.Events.Where(item => item?.NeedsRetry == true).Select(item => item.EventId).ToHashSet();
        if (retryIds.Count > 0)
        {
            retryIds.ExceptWith(receipt.Events.Where(item => item?.Status is "saved" or "duplicate" or "rejected")
                .Select(item => item.EventId));
        }

        return retryIds;
    }

    // 참여 상태나 계정이 바뀌면 그 전에 모은 이벤트를 보내지 않는다.
    private void Discard()
    {
        _generation++;
        _queue.Clear();
        _sendsRest = false;
        LastAction = null;
        _unknownRequest = null;
        _coolingCount = 0;
        Discarded?.Invoke();
    }
}
