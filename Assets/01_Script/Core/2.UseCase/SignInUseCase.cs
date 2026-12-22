using Cysharp.Threading.Tasks;

// 이메일과 비밀번호로 로그인한다.
public class SignInUseCase
{
    private readonly AuthManager _authManager;

    public SignInUseCase(AuthManager authManager)
    {
        _authManager = authManager;
    }

    public UniTask<string> ExecuteAsync(string email, string password)
    {
        return _authManager.SignInAsync(email.Trim(), password);
    }
}
