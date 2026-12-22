using System;
using Cysharp.Threading.Tasks;

// 로그인하고 서버가 알아본 유저 ID를 확인한다.
public class AuthManager
{
    private readonly AuthRepository _authRepository;
    private readonly PingRepository _pingRepository;

    public AuthManager(AuthRepository authRepository, PingRepository pingRepository)
    {
        _authRepository = authRepository;
        _pingRepository = pingRepository;
    }

    public async UniTask<string> SignInAsync(string email, string password)
    {
        await _authRepository.SignInAsync(email, password);
        PingResponseDto response = await _pingRepository.PingAsync(Guid.NewGuid().ToString());
        return response.Result.UserId;
    }
}
