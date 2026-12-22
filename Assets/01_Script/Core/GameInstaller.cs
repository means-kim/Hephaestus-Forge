using Supabase;
using UnityEngine;

// GameScene의 객체를 만들고 연결한다.
public class GameInstaller : MonoBehaviour
{
    [SerializeField] private SignInView _signInView;

    private void Awake()
    {
        // Repository
        Client client = SupabaseClientFactory.Create();
        var authRepository = new AuthRepository(client);
        var pingRepository = new PingRepository(client);

        // Manager
        var authManager = new AuthManager(authRepository, pingRepository);

        // UseCase
        var signInUseCase = new SignInUseCase(authManager);

        // UI
        _signInView.Initialize(signInUseCase);
    }
}
