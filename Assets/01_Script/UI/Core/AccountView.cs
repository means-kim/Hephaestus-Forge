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

    public void Initialize(SignOutUseCase signOutUseCase)
    {
        _signOutUseCase = signOutUseCase;
        _signOutButton.onClick.AddListener(() => SignOutAsync().Forget());
    }

    public void Show(string loginId)
    {
        _loginIdText.text = loginId;
        gameObject.SetActive(true);
    }

    private async UniTaskVoid SignOutAsync()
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
        _signInView.Show();
    }
}
