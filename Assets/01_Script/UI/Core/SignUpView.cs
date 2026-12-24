using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 가입 양식. 비밀번호를 잊으면 복구할 수 없다는 안내는 프리팹의 문구에 적는다.
public class SignUpView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _form;
    [SerializeField] private TMP_InputField _idInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private TMP_InputField _passwordConfirmInput;
    [SerializeField] private PasswordRevealView _passwordReveal;
    [SerializeField] private Button _signUpButton;
    [SerializeField] private Button _backButton;
    [SerializeField] private TMP_Text _messageText;

    private SignUpUseCase _signUpUseCase;

    public event Action<string> SignedIn;
    public event Action Failed;
    public event Action BackRequested;

    public bool IsBusy { get; private set; }

    public Selectable FirstInput => _idInput;

    public void Initialize(SignUpUseCase signUpUseCase)
    {
        _signUpUseCase = signUpUseCase;
        _passwordReveal.Initialize();
        _signUpButton.onClick.AddListener(Submit);
        _backButton.onClick.AddListener(() => BackRequested?.Invoke());
        _idInput.onSubmit.AddListener(_ => SubmitFilled());
        _passwordInput.onSubmit.AddListener(_ => SubmitFilled());
        _passwordConfirmInput.onSubmit.AddListener(_ => SubmitFilled());
    }

    public void Show()
    {
        _passwordInput.text = string.Empty;
        _passwordConfirmInput.text = string.Empty;
        _passwordReveal.Hide();
        _messageText.text = string.Empty;
        gameObject.SetActive(true);
    }

    // Enter는 빈 칸이 있으면 그 칸으로 옮기고, 모두 채웠을 때만 보낸다.
    private void SubmitFilled()
    {
        if (!FormKeyNavigation.SelectEmpty(_idInput, _passwordInput, _passwordConfirmInput))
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
        _messageText.text = "계정을 만들고 있습니다.";
        string loginId = null;
        try
        {
            loginId = await _signUpUseCase.ExecuteAsync(_idInput.text, _passwordInput.text, _passwordConfirmInput.text);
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
