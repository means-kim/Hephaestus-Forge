using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Supabase;
using Supabase.Gotrue;
using Supabase.Gotrue.Exceptions;
using Client = Supabase.Client;

// Supabase 인증 요청을 보낸다.
public class AuthRepository
{
    private readonly Client _client;

    public AuthRepository(Client client)
    {
        _client = client;
    }

    // 인증 세션이 끝나는 시각. 로그인하지 않았으면 null이다.
    public DateTime? SessionExpiresAt
    {
        get
        {
            Session session = _client.Auth.CurrentSession;
            return session?.CreatedAt.ToUniversalTime().AddSeconds(session.ExpiresIn);
        }
    }

    public async UniTask SignInAsync(string authIdentifier, string password)
    {
        try
        {
            await _client.Auth.SignInWithPassword(authIdentifier, password);
        }
        catch (GotrueException exception)
        {
            throw new AuthFailureException(ToFailure(exception), exception);
        }
    }

    // 최초 표기(loginId)는 서버가 프로필을 만들 때 읽는다.
    public async UniTask SignUpAsync(string authIdentifier, string password, string loginId)
    {
        var options = new SignUpOptions { Data = new Dictionary<string, object> { { "login_id", loginId } } };
        try
        {
            await _client.Auth.SignUp(authIdentifier, password, options);
        }
        catch (GotrueException exception)
        {
            throw new AuthFailureException(ToFailure(exception), exception);
        }
    }

    public async UniTask SignOutAsync()
    {
        try
        {
            await _client.Auth.SignOut(Constants.SignOutScope.Local);
        }
        catch (GotrueException)
        {
            // 서버에서 이미 끝난 세션이면 로그아웃 요청이 거절된다. 이 실행에서는 로그아웃한 것으로 본다.
        }
    }

    public async UniTask RefreshSessionAsync()
    {
        try
        {
            await _client.Auth.RefreshSession();
        }
        catch (GotrueException exception)
        {
            throw new AuthFailureException(ToFailure(exception), exception);
        }
    }

    private static AuthFailure ToFailure(GotrueException exception)
    {
        return exception.ErrorCode switch
        {
            "invalid_credentials" => AuthFailure.WrongCredentials,
            "user_already_exists" => AuthFailure.DuplicateLoginId,
            "email_exists" => AuthFailure.DuplicateLoginId,
            "weak_password" => AuthFailure.WeakPassword,
            "over_request_rate_limit" => AuthFailure.TooManyRequests,
            "refresh_token_not_found" => AuthFailure.SessionExpired,
            "refresh_token_already_used" => AuthFailure.SessionExpired,
            "session_not_found" => AuthFailure.SessionExpired,
            "session_expired" => AuthFailure.SessionExpired,
            _ => AuthFailure.Unknown
        };
    }
}
