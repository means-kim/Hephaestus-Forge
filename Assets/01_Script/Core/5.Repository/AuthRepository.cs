using Cysharp.Threading.Tasks;
using Supabase;

// Supabase 인증 요청을 보낸다.
public class AuthRepository
{
    private readonly Client _client;

    public AuthRepository(Client client)
    {
        _client = client;
    }

    public async UniTask SignInAsync(string email, string password)
    {
        await _client.Auth.SignInWithPassword(email, password);
    }
}
