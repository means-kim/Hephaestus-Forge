using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 로그인한 ID를 보여 주고 로그아웃한다.
public class AccountView : MonoBehaviour
{
    [SerializeField] private TMP_Text _loginIdText;
    [SerializeField] private Button _signOutButton;

    private SignOutUseCase _signOutUseCase;

    public event Action SignedIn;
    public event Action SignedOut;

    // 세션 만료처럼 이유가 있어 다시 로그인해야 한다. 직접 로그아웃하면 부르지 않는다.
    public event Action<string> LoginRequired;

    public bool IsSignedIn { get; private set; }

    public void Initialize(SignOutUseCase signOutUseCase)
    {
        _signOutUseCase = signOutUseCase;
        _signOutButton.onClick.AddListener(() => SignOut(string.Empty));
    }

    public void Show(string loginId)
    {
        _loginIdText.text = loginId;
        IsSignedIn = true;
        gameObject.SetActive(true);
        SignedIn?.Invoke();
    }

    // message는 로그인 창에 보일 이유다. 비어 있으면 창을 열지 않고 타이틀로 돌아간다.
    public void SignOut(string message)
    {
        SignOutAsync(message).Forget();
    }

    private async UniTaskVoid SignOutAsync(string message)
    {
        _signOutButton.interactable = false;
        try
        {
            await _signOutUseCase.ExecuteAsync();
        }
        catch (Exception exception)
        {
            // 서버에 알리지 못해도 이 화면에서는 로그아웃한다.
            Debug.LogWarning(exception);
        }

        _signOutButton.interactable = true;
        gameObject.SetActive(false);
        IsSignedIn = false;
        SignedOut?.Invoke();
        if (!string.IsNullOrEmpty(message))
        {
            LoginRequired?.Invoke(message);
        }
    }
}
