using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 가입 화면. 비밀번호를 잊으면 복구할 수 없다는 안내는 씬의 문구에 적는다.
public class SignUpView : MonoBehaviour
{
    [SerializeField] private TMP_InputField _idInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private TMP_InputField _passwordConfirmInput;
    [SerializeField] private Button _showPasswordButton;
    [SerializeField] private Button _signUpButton;
    [SerializeField] private Button _backButton;
    [SerializeField] private TMP_Text _messageText;
    [SerializeField] private SignInView _signInView;
    [SerializeField] private AccountView _accountView;

    private SignUpUseCase _signUpUseCase;

    public void Initialize(SignUpUseCase signUpUseCase)
    {
        _signUpUseCase = signUpUseCase;
        AccountPanelLayout.ApplyForm(this);
        _showPasswordButton.onClick.AddListener(TogglePassword);
        _signUpButton.onClick.AddListener(() => SignUpAsync().Forget());
        _backButton.onClick.AddListener(Back);
    }

    public void Show()
    {
        _passwordInput.text = string.Empty;
        _passwordConfirmInput.text = string.Empty;
        _messageText.text = string.Empty;
        SetPasswordType(TMP_InputField.ContentType.Password);
        gameObject.SetActive(true);
    }

    private void Back()
    {
        gameObject.SetActive(false);
        _signInView.Show();
    }

    private void TogglePassword()
    {
        bool isHidden = _passwordInput.contentType == TMP_InputField.ContentType.Password;
        SetPasswordType(isHidden ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password);
    }

    private void SetPasswordType(TMP_InputField.ContentType contentType)
    {
        _passwordInput.contentType = contentType;
        _passwordConfirmInput.contentType = contentType;
        _passwordInput.ForceLabelUpdate();
        _passwordConfirmInput.ForceLabelUpdate();
    }

    private async UniTaskVoid SignUpAsync()
    {
        SetInteractable(false);
        _messageText.text = "계정을 만들고 있습니다.";
        try
        {
            string loginId = await _signUpUseCase.ExecuteAsync(_idInput.text, _passwordInput.text, _passwordConfirmInput.text);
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
        _signUpButton.interactable = interactable;
        _backButton.interactable = interactable;
    }
}
