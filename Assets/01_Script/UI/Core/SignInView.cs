using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 로그인 화면
public class SignInView : MonoBehaviour
{
    [SerializeField] private TMP_InputField _idInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private Button _signInButton;
    [SerializeField] private Button _openSignUpButton;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private SignUpView _signUpView;
    [SerializeField] private AccountView _accountView;

    private SignInUseCase _signInUseCase;

    public void Initialize(SignInUseCase signInUseCase)
    {
        _signInUseCase = signInUseCase;
        AccountPanelLayout.ApplyForm(this);
        _signInButton.onClick.AddListener(() => SignInAsync().Forget());
        _openSignUpButton.onClick.AddListener(OpenSignUp);
    }

    public void Show(string message = "")
    {
        _passwordInput.text = string.Empty;
        _messageText.text = message;
        gameObject.SetActive(true);
    }

    private void OpenSignUp()
    {
        gameObject.SetActive(false);
        _signUpView.Show();
    }

    private async UniTaskVoid SignInAsync()
    {
        SetInteractable(false);
        _messageText.text = "로그인 중입니다.";
        try
        {
            string loginId = await _signInUseCase.ExecuteAsync(_idInput.text, _passwordInput.text);
            gameObject.SetActive(false);
            _accountView.Show(loginId);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(exception);
            _messageText.text = AuthMessage.From(exception);
        }
        finally
        {
            SetInteractable(true);
        }
    }

    private void SetInteractable(bool interactable)
    {
        _signInButton.interactable = interactable;
        _openSignUpButton.interactable = interactable;
    }
}
