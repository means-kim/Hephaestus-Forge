using Cysharp.Threading.Tasks;

// 로그아웃한다.
public class SignOutUseCase
{
    private readonly AuthManager _authManager;

    public SignOutUseCase(AuthManager authManager)
    {
        _authManager = authManager;
    }

    public UniTask ExecuteAsync()
    {
        return _authManager.SignOutAsync();
    }
}
