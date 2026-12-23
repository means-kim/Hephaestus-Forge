using System;
using System.Text.Json;
using Supabase.Postgrest.Exceptions;

// 게임 요청을 한 번 보낸 기록. 다시 보내면 같은 요청 ID로 새로 만든다.
public class AnalyticsRequestAttempt
{
    private const int SuccessCode = 200;

    private readonly string _rpcName;
    private readonly int _index;
    private readonly DateTime _sentAt;
    private readonly double _sentAtMs;
    private double? _receivedAtMs;
    private int? _responseCode;
    private bool _isSuccess;
    private bool _isEnded;
    private string _errorType;

    // index는 이 요청을 몇 번째로 보내는지다. 1부터 센다.
    public AnalyticsRequestAttempt(string rpcName, string requestId, int index, DateTime sentAt, double sentAtMs)
    {
        _rpcName = rpcName;
        RequestId = requestId;
        _index = index;
        _sentAt = sentAt;
        _sentAtMs = sentAtMs;
    }

    public string RequestId { get; }

    public bool HasResponse => _responseCode != null;

    // 거절은 errorCode로, 응답을 받지 못한 실패는 exception으로 온다. 제한 시간이 지난 뒤에 온 응답은 쓰지 않으므로 남기지 않는다.
    public void End(string errorCode, Exception exception, double nowMs)
    {
        if (nowMs - _sentAtMs >= RequestPolicy.GetLimit(_rpcName).TotalMilliseconds)
        {
            return;
        }

        _isEnded = true;
        _responseCode = GetResponseCode(exception);
        _receivedAtMs = HasResponse ? nowMs : null;
        _isSuccess = exception == null && errorCode == null;
        _errorType = exception == null ? errorCode : GetErrorType(exception);
    }

    // 제한 시간 안에 끝나지 않은 시도는 시간 초과다. inputBlockMs는 입력을 막던 요청이 끝났을 때만 있다.
    public AnalyticsEventDataDto ToData(long? inputBlockMs)
    {
        double? latencyMs = _receivedAtMs - _sentAtMs;
        return new AnalyticsEventDataDto
        {
            RequestType = _rpcName,
            AttemptIndex = _index,
            RetryCount = _index - 1,
            SentAt = AnalyticsTime.ToText(_sentAt),
            ReceivedAt = latencyMs == null ? null : AnalyticsTime.ToText(_sentAt.AddMilliseconds(latencyMs.Value)),
            LatencyMs = (long?)latencyMs,
            ResponseCode = _responseCode,
            IsSuccess = _isSuccess,
            IsTimeout = !_isEnded,
            InputBlockMs = inputBlockMs,
            ErrorType = _isEnded ? _errorType : "NETWORK_TIMEOUT"
        };
    }

    // 서버에 닿지 못했으면 null이다. 형식이 깨진 응답은 정상 코드로 왔다.
    private static int? GetResponseCode(Exception exception)
    {
        if (exception == null || exception.InnerException is JsonException)
        {
            return SuccessCode;
        }

        int code = (exception.InnerException as PostgrestException)?.StatusCode ?? 0;
        return code == 0 ? null : code;
    }

    private static string GetErrorType(Exception exception)
    {
        return exception.InnerException switch
        {
            JsonException => "INVALID_RESPONSE",
            PostgrestException => "HTTP_ERROR",
            _ => "NETWORK_ERROR"
        };
    }
}
