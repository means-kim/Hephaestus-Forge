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
    [SerializeField] private SignInView _signInView;

    private SignOutUseCase _signOutUseCase;

    public event Action SignedIn;
    public event Action SignedOut;

    public bool IsSignedIn { get; private set; }

    public void Initialize(SignOutUseCase signOutUseCase)
    {
        _signOutUseCase = signOutUseCase;
        // 이 패널은 씬에서 절반 크기로 표시한다.
        _loginIdText.fontSize = 36f;
        AccountPanelLayout.Apply(this, 688f, 100f, 24);
        _signOutButton.onClick.AddListener(() => SignOut(string.Empty));
    }

    public void Show(string loginId)
    {
        _loginIdText.text = loginId;
        IsSignedIn = true;
        gameObject.SetActive(true);
        SignedIn?.Invoke();
    }

    // message는 로그인 화면에 보일 이유다.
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
        _signInView.Show(message);
    }
}
