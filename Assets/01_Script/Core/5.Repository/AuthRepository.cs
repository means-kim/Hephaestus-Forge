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
        await _client.Auth.SignOut(Constants.SignOutScope.Local);
    }

    public async UniTask RefreshSessionAsync()
    {
        await _client.Auth.RefreshSession();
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
            _ => AuthFailure.Unknown
        };
    }
}
