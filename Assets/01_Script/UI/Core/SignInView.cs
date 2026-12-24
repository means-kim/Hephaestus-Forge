using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 로그인 양식. 창을 여닫고 가입 양식으로 바꾸는 일은 LoginPopupView가 맡는다.
public class SignInView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _form;
    [SerializeField] private TMP_InputField _idInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private PasswordRevealView _passwordReveal;
    [SerializeField] private Button _signInButton;
    [SerializeField] private Button _openSignUpButton;
    [SerializeField] private Button _backButton;
    [SerializeField] private TMP_Text _messageText;

    private SignInUseCase _signInUseCase;

    public event Action<string> SignedIn;
    public event Action Failed;
    public event Action SignUpRequested;
    public event Action BackRequested;

    public bool IsBusy { get; private set; }

    public Selectable FirstInput => _idInput;

    public void Initialize(SignInUseCase signInUseCase)
    {
        _signInUseCase = signInUseCase;
        _passwordReveal.Initialize();
        _signInButton.onClick.AddListener(Submit);
        _openSignUpButton.onClick.AddListener(() => SignUpRequested?.Invoke());
        _backButton.onClick.AddListener(() => BackRequested?.Invoke());
        _idInput.onSubmit.AddListener(_ => SubmitFilled());
        _passwordInput.onSubmit.AddListener(_ => SubmitFilled());
    }

    public void Show(string message)
    {
        _passwordInput.text = string.Empty;
        _passwordReveal.Hide();
        _messageText.text = message;
        gameObject.SetActive(true);
    }

    // Enter는 빈 칸이 있으면 그 칸으로 옮기고, 모두 채웠을 때만 보낸다.
    private void SubmitFilled()
    {
        if (!FormKeyNavigation.SelectEmpty(_idInput, _passwordInput))
        {
            Submit();
        }
    }

    private void Submit()
    {
        if (!IsBusy)
        {
            SubmitAsync().Forget();
        }
    }

    private async UniTaskVoid SubmitAsync()
    {
        SetBusy(true);
        _messageText.text = "로그인 중입니다.";
        string loginId = null;
        try
        {
            loginId = await _signInUseCase.ExecuteAsync(_idInput.text, _passwordInput.text);
        }
        catch (Exception exception)
        {
            Debug.LogWarning(exception);
            _messageText.text = AuthMessage.From(exception);
        }
        finally
        {
            SetBusy(false);
        }

        if (loginId == null)
        {
            Failed?.Invoke();
            return;
        }

        SignedIn?.Invoke(loginId);
    }

    private void SetBusy(bool busy)
    {
        IsBusy = busy;
        _form.interactable = !busy;
    }
}
