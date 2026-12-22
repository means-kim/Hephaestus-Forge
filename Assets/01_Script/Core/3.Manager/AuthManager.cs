using System;
using Cysharp.Threading.Tasks;

// 가입, 로그인, 로그아웃과 인증 세션 갱신을 맡는다.
public class AuthManager
{
    // 만료 직전에 보낸 요청이 거절되지 않도록 미리 갱신한다.
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(1);

    private readonly AuthRepository _authRepository;
    private readonly PlayerRepository _playerRepository;

    public AuthManager(AuthRepository authRepository, PlayerRepository playerRepository)
    {
        _authRepository = authRepository;
        _playerRepository = playerRepository;
    }

    // 로그인하지 않았으면 null이다.
    public PlayerStateDto Player { get; private set; }

    public async UniTask SignInAsync(string loginId, string password)
    {
        await _authRepository.SignInAsync(LoginId.ToAuthIdentifier(loginId), password);
        await InitializePlayerAsync();
    }

    // 가입하면 바로 로그인된 상태가 된다.
    public async UniTask SignUpAsync(string loginId, string password)
    {
        await _authRepository.SignUpAsync(LoginId.ToAuthIdentifier(loginId), password, loginId);
        await InitializePlayerAsync();
    }

    public async UniTask SignOutAsync()
    {
        Player = null;
        await _authRepository.SignOutAsync();
    }

    // 서버를 호출하기 전에 부른다. 만료가 가까울 때만 갱신한다.
    public async UniTask RefreshSessionIfNeededAsync()
    {
        if (_authRepository.SessionExpiresAt - DateTime.UtcNow < RefreshMargin)
        {
            await _authRepository.RefreshSessionAsync();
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

        await SignOutAsync();
        throw new AuthFailureException(failure.Value);
    }

    private async UniTask InitializePlayerAsync()
    {
        RpcResponseDto<PlayerStateDto> response = await _playerRepository.InitializeAsync(Guid.NewGuid().ToString());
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
