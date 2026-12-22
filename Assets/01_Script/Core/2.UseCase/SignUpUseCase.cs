using Cysharp.Threading.Tasks;

// 비밀번호 확인을 거쳐 가입하고 바로 로그인한다.
public class SignUpUseCase
{
    private readonly AuthManager _authManager;

    public SignUpUseCase(AuthManager authManager)
    {
        _authManager = authManager;
    }

    public async UniTask<string> ExecuteAsync(string loginId, string password, string passwordConfirm)
    {
        if (password != passwordConfirm)
        {
            throw new AuthFailureException(AuthFailure.PasswordMismatch);
        }

        await _authManager.SignUpAsync(loginId, password);
        return _authManager.Player.Profile.LoginId;
    }
}
