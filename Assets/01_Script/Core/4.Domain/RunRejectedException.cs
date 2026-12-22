using System;

// 서버가 회차 시작이나 이어하기를 거절했다. 다른 곳에서 회차가 바뀌었으므로 타이틀 정보를 다시 받아야 한다.
public class RunRejectedException : Exception
{
    public RunRejectedException(string errorCode)
        : base($"Run rejected: {errorCode}")
    {
    }
}
