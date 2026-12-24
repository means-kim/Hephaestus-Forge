using System;
using Cysharp.Threading.Tasks;

// 가입, 로그인, 로그아웃과 인증 세션 갱신을 맡는다.
public class AuthManager
{
    // 만료 직전에 보낸 요청이 거절되지 않도록 미리 갱신한다.
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);

    private readonly AuthRepository _authRepository;
    private readonly PlayerRepository _playerRepository;
    private readonly RequestManager _requestManager;

    // 제한 시간이 지나 화면은 풀렸지만 아직 끝나지 않은 로그인도 포함한다.
    private bool _isAuthenticating;
    private int _pendingSignOuts;
    private UniTask _refreshing;
    private PlayerStateDto _refreshOwner;

    public AuthManager(AuthRepository authRepository, PlayerRepository playerRepository, RequestManager requestManager)
    {
        _authRepository = authRepository;
        _playerRepository = playerRepository;
        _requestManager = requestManager;
    }

    // 로그인을 유지한 채 인증 세션을 갱신했다.
    public event Action SessionRefreshed;

    // 로그인하지 않았으면 null이다.
    public PlayerStateDto Player { get; private set; }

    // 서버가 세션을 끝낸 이유. 다시 로그인할 때 알린다.
    public AuthFailure EndReason { get; private set; } = AuthFailure.SessionExpired;

    public UniTask SignInAsync(string loginId, string password)
    {
        string authIdentifier = LoginId.ToAuthIdentifier(loginId);
        return StartSessionAsync(() => _authRepository.SignInAsync(authIdentifier, password));
    }

    // 가입하면 바로 로그인된 상태가 된다.
    public UniTask SignUpAsync(string loginId, string password)
    {
        string authIdentifier = LoginId.ToAuthIdentifier(loginId);
        return StartSessionAsync(() => _authRepository.SignUpAsync(authIdentifier, password, loginId));
    }

    public async UniTask SignOutAsync()
    {
        Player = null;
        try
        {
            await RequestManager.LimitAsync(RequestPolicy.AuthLimit, async () =>
            {
                // 화면 제한 시간이 끝나도 SDK가 뒤늦게 현재 세션을 지울 수 있다.
                _pendingSignOuts++;
                try
                {
                    await _authRepository.SignOutAsync();
                    return true;
                }
                finally
                {
                    _pendingSignOuts--;
                }
            });
        }
        catch (RequestFailedException)
        {
            // 서버에 알리지 못해도 이 실행에서는 로그아웃한 것으로 본다.
        }
    }

    // 로그인이 필요한 호출을 감싼다. 만료가 가까우면 미리 갱신하고, 토큰이 거절되면 갱신해 한 번 더 부른다.
    public async UniTask<T> CallWithSessionAsync<T>(Func<UniTask<T>> call)
    {
        PlayerStateDto owner = Player;
        if (_authRepository.SessionExpiresAt - DateTime.UtcNow < RefreshMargin)
        {
            await RefreshSessionAsync();
            EnsureOwner(owner);
        }

        try
        {
            return await call();
        }
        catch (RequestFailedException exception) when (exception.Failure == RequestFailure.Unauthorized && Player == owner)
        {
            await RefreshSessionAsync();
            EnsureOwner(owner);
            return await call();
        }
    }

    private void EnsureOwner(PlayerStateDto owner)
    {
        if (Player != owner)
        {
            throw new RequestFailedException(RequestFailure.Unauthorized, null);
        }
    }

    // 서버가 세션을 거절했으면 로그아웃하고 이유를 알린다.
    public async UniTask ThrowIfSessionEndedAsync(string errorCode)
    {
        AuthFailure? failure = errorCode switch
        {
            RpcErrorCode.SessionReplaced => AuthFailure.SessionReplaced,
            RpcErrorCode.AuthRequired => AuthFailure.SessionExpired,
            _ => null
        };
        if (failure == null)
        {
            return;
        }

        EndReason = failure.Value;
        await SignOutAsync();
        throw new AuthFailureException(failure.Value);
    }

    private UniTask RefreshSessionAsync()
    {
        // 주기 저장과 행동 요청이 겹쳐도 갱신은 한 번만 한다.
        if (_refreshOwner != Player || _refreshing.Status != UniTaskStatus.Pending)
        {
            _refreshOwner = Player;
            _refreshing = RefreshOnceAsync(Player).Preserve();
        }

        return _refreshing;
    }

    private async UniTask RefreshOnceAsync(PlayerStateDto owner)
    {
        try
        {
            await _authRepository.RefreshSessionAsync();
        }
        catch (AuthFailureException exception) when (exception.Failure == AuthFailure.TooManyRequests)
        {
            // 갱신 한도는 세션 만료가 아니다. 재시도 횟수는 원래 요청의 정책에 맡긴다.
            throw new RequestFailedException(RequestFailure.Transient, exception);
        }
        catch (AuthFailureException exception)
        {
            if (Player != owner)
            {
                return;
            }

            // 갱신이 거절되면 다시 로그인해야 한다. 통신 실패는 여기로 오지 않는다.
            Player = null;
            EndReason = AuthFailure.SessionExpired;
            throw new AuthFailureException(AuthFailure.SessionExpired, exception);
        }

        if (Player == owner)
        {
            SessionRefreshed?.Invoke();
        }
    }

    // 인증하고 계정 상태를 받는다. 제한 시간이 지난 뒤 늦게 끝나도 로그인되지 않도록 Player는 마지막에 정한다.
    private async UniTask StartSessionAsync(Func<UniTask> authenticate)
    {
        // 앞선 로그인이 늦게 끝나면 새 세션을 덮어쓰므로 완전히 끝날 때까지 받지 않는다.
        if (_isAuthenticating || _pendingSignOuts > 0 || _refreshing.Status == UniTaskStatus.Pending)
        {
            throw new RequestFailedException(RequestFailure.Transient, null);
        }

        string requestId = Guid.NewGuid().ToString();
        RpcResponseDto<PlayerStateDto> response = await _requestManager.ExecuteOnceAsync(RequestPolicy.AuthLimit, async () =>
        {
            _isAuthenticating = true;
            try
            {
                await authenticate();
                return await _playerRepository.InitializeAsync(requestId);
            }
            finally
            {
                _isAuthenticating = false;
            }
        });
        if (response.Success)
        {
            Player = response.Result;
            return;
        }

        await ThrowIfSessionEndedAsync(response.ErrorCode);
        await SignOutAsync();
        throw new AuthFailureException(AuthFailure.Unknown);
    }
}
