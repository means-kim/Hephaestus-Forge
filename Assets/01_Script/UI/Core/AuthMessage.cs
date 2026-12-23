using System;

// 인증 실패 이유를 화면 문구로 바꾼다.
public static class AuthMessage
{
    public static string From(Exception exception)
    {
        if (exception is RequestFailedException)
        {
            return "연결에 실패했습니다. 다시 시도해 주세요.";
        }

        AuthFailure failure = exception is AuthFailureException authFailure ? authFailure.Failure : AuthFailure.Unknown;
        return failure switch
        {
            AuthFailure.InvalidLoginId => "아이디는 영문·숫자 4~16자로 입력해 주세요.",
            AuthFailure.PasswordMismatch => "비밀번호가 일치하지 않습니다.",
            AuthFailure.WrongCredentials => "아이디나 비밀번호가 틀렸습니다.",
            AuthFailure.DuplicateLoginId => "이미 사용 중인 아이디입니다.",
            AuthFailure.WeakPassword => "비밀번호가 너무 약합니다.",
            AuthFailure.TooManyRequests => "시도 횟수가 많습니다. 잠시 후 다시 시도해 주세요.",
            AuthFailure.SessionReplaced => "다른 곳에서 로그인했습니다.",
            AuthFailure.SessionExpired => "세션이 만료됐습니다. 다시 로그인해 주세요.",
            _ => "요청에 실패했습니다. 다시 시도해 주세요."
        };
    }
}
