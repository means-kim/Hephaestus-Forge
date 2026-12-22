using System;

// 화면에 이유를 알려야 하는 인증 실패
public class AuthFailureException : Exception
{
    public AuthFailureException(AuthFailure failure, Exception innerException = null)
        : base(failure.ToString(), innerException)
    {
        Failure = failure;
    }

    public AuthFailure Failure { get; }
}
