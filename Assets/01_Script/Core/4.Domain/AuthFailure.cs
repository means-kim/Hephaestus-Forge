// 로그인과 가입이 실패한 이유
public enum AuthFailure
{
    Unknown,
    InvalidLoginId,
    PasswordMismatch,
    WrongCredentials,
    DuplicateLoginId,
    WeakPassword,
    TooManyRequests,
    SessionReplaced,
    SessionExpired
}
