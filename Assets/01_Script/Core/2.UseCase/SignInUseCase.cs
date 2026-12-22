using Cysharp.Threading.Tasks;

// ID와 비밀번호로 로그인하고 최초 가입 때의 ID 표기를 돌려준다.
public class SignInUseCase
{
    private readonly AuthManager _authManager;

    public SignInUseCase(AuthManager authManager)
    {
        _authManager = authManager;
    }

    public async UniTask<string> ExecuteAsync(string loginId, string password)
    {
        await _authManager.SignInAsync(loginId, password);
        return _authManager.Player.Profile.LoginId;
    }
}
