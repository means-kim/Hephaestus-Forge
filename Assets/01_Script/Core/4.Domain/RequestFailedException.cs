using System;

// 서버의 확정 응답을 받지 못했다. 골드 부족 같은 거절은 응답이므로 여기에 들어오지 않는다.
public class RequestFailedException : Exception
{
    public RequestFailedException(RequestFailure failure, Exception innerException)
        : base(failure.ToString(), innerException)
    {
        Failure = failure;
    }

    public RequestFailure Failure { get; }
}
