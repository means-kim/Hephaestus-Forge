using Supabase;
using UnityEngine;

// GameScene의 객체를 만들고 연결한다.
public class GameInstaller : MonoBehaviour
{
    [SerializeField] private SignInView _signInView;
    [SerializeField] private SignUpView _signUpView;
    [SerializeField] private AccountView _accountView;

    private void Awake()
    {
        // Repository
        Client client = SupabaseClientFactory.Create();
        var authRepository = new AuthRepository(client);
        var playerRepository = new PlayerRepository(client);
        var masterDataRepository = new MasterDataRepository(client);

        // Manager
        var authManager = new AuthManager(authRepository, playerRepository);
        // 새 게임과 이어하기(CORE-09)에서 회차의 버전으로 불러온다.
        var masterDataManager = new MasterDataManager(masterDataRepository, authManager);

        // UseCase
        var signInUseCase = new SignInUseCase(authManager);
        var signUpUseCase = new SignUpUseCase(authManager);
        var signOutUseCase = new SignOutUseCase(authManager);

        // UI
        _signInView.Initialize(signInUseCase);
        _signUpView.Initialize(signUpUseCase);
        _accountView.Initialize(signOutUseCase);
    }
}
