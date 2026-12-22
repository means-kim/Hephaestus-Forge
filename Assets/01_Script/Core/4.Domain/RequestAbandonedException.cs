using System;

// 필수 요청이 끝내 실패해 플레이어가 타이틀로 돌아가기를 골랐다. 포기나 결과 확인으로 기록하지 않는다.
public class RequestAbandonedException : Exception
{
    public RequestAbandonedException(Exception innerException)
        : base("Request abandoned", innerException)
    {
    }
}
