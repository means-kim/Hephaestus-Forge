using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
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
    public virtual DateTime? SessionExpiresAt
    {
        get
        {
            Session session = _client.Auth.CurrentSession;
            return session?.CreatedAt.ToUniversalTime().AddSeconds(session.ExpiresIn);
        }
    }

    public UniTask SignInAsync(string authIdentifier, string password)
    {
        return CallAsync(() => _client.Auth.SignInWithPassword(authIdentifier, password));
    }

    // 최초 표기(loginId)는 서버가 프로필을 만들 때 읽는다.
    public UniTask SignUpAsync(string authIdentifier, string password, string loginId)
    {
        var options = new SignUpOptions { Data = new Dictionary<string, object> { { "login_id", loginId } } };
        return CallAsync(() => _client.Auth.SignUp(authIdentifier, password, options));
    }

    public virtual async UniTask SignOutAsync()
    {
        try
        {
            await CallAsync(() => _client.Auth.SignOut(Constants.SignOutScope.Local));
        }
        catch (AuthFailureException)
        {
            // 서버에서 이미 끝난 세션이면 로그아웃 요청이 거절된다. 이 실행에서는 로그아웃한 것으로 본다.
        }
    }

    public virtual UniTask RefreshSessionAsync()
    {
        return CallAsync(() => _client.Auth.RefreshSession());
    }

    // 서버가 거절하면 AuthFailureException, 통신에 실패하면 RequestFailedException을 던진다.
    private static async UniTask CallAsync(Func<Task> call)
    {
        try
        {
            await call();
        }
        catch (GotrueException exception) when (IsTransient(exception))
        {
            throw new RequestFailedException(RequestFailure.Transient, exception);
        }
        catch (HttpRequestException exception)
        {
            throw new RequestFailedException(RequestFailure.Transient, exception);
        }
        catch (GotrueException exception)
        {
            throw new AuthFailureException(ToFailure(exception), exception);
        }
    }

    private static bool IsTransient(GotrueException exception)
    {
        return exception.Reason switch
        {
            FailureHint.Reason.Offline => true,
            FailureHint.Reason.NetworkError => true,
            FailureHint.Reason.CloudflareNetworkError => true,
            _ => exception.StatusCode >= 500
        };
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
            _ when exception.StatusCode == 429 => AuthFailure.TooManyRequests,
            _ => AuthFailure.Unknown
        };
    }
}
