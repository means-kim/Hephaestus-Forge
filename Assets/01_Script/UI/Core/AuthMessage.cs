using System;

// 인증 실패 이유를 화면 문구로 바꾼다. 한글 폰트가 없어 영어로 표시한다.
public static class AuthMessage
{
    public static string From(Exception exception)
    {
        if (exception is RequestFailedException)
        {
            return "Connection failed. Try again";
        }

        AuthFailure failure = exception is AuthFailureException authFailure ? authFailure.Failure : AuthFailure.Unknown;
        return failure switch
        {
            AuthFailure.InvalidLoginId => "ID must be 4-16 letters or numbers",
            AuthFailure.PasswordMismatch => "Passwords do not match",
            AuthFailure.WrongCredentials => "Wrong ID or password",
            AuthFailure.DuplicateLoginId => "This ID is already taken",
            AuthFailure.WeakPassword => "Password is too weak",
            AuthFailure.TooManyRequests => "Too many attempts. Try again later",
            AuthFailure.SessionReplaced => "Signed in from another place",
            AuthFailure.SessionExpired => "Session expired. Sign in again",
            _ => "Request failed. Try again"
        };
    }
}
