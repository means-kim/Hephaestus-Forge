using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 타이틀 위에 뜨는 로그인 창. 같은 창틀 안에서 로그인과 가입 양식을 바꾼다.
public class LoginPopupView : MonoBehaviour
{
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private Button _closeButton;
    [SerializeField] private SignInView _signInView;
    [SerializeField] private SignUpView _signUpView;
    [SerializeField] private InputActionReference _cancel;

    private readonly MenuSelection _selection = new();

    public event Action<string> SignedIn;
    public event Action Dismissed;

    private bool IsBusy => _signInView.IsBusy || _signUpView.IsBusy;

    public void Initialize()
    {
        _closeButton.onClick.AddListener(Dismiss);
        _signInView.SignedIn += Complete;
        _signUpView.SignedIn += Complete;
        _signInView.Failed += SelectFirst;
        _signUpView.Failed += SelectFirst;
        _signInView.SignUpRequested += ShowSignUp;
        _signInView.BackRequested += Back;
        _signUpView.BackRequested += Back;
        gameObject.SetActive(false);
    }

    // message는 다시 로그인해야 하는 이유다. 직접 열면 비어 있다.
    public void Open(string message)
    {
        gameObject.SetActive(true);
        ShowSignIn(message);
    }

    private void Update()
    {
        if (_cancel.action.WasPressedThisFrame())
        {
            Back();
        }
    }

    private void LateUpdate() => _selection.Apply();

    // ESC와 뒤로가기는 한 단계씩 돌아간다.
    private void Back()
    {
        if (IsBusy)
        {
            return;
        }

        if (_signUpView.gameObject.activeSelf)
        {
            ShowSignIn(string.Empty);
            return;
        }

        Dismiss();
    }

    // 요청을 보낸 뒤에 닫으면 늦은 성공이 타이틀에서 로그인되므로 응답까지 닫지 않는다.
    private void Dismiss()
    {
        if (IsBusy)
        {
            return;
        }

        Close();
        Dismissed?.Invoke();
    }

    private void Complete(string loginId)
    {
        Close();
        SignedIn?.Invoke(loginId);
    }

    private void Close()
    {
        _selection.Change(transform, null);
        gameObject.SetActive(false);
    }

    private void ShowSignIn(string message)
    {
        _titleText.text = "로그인";
        _signUpView.gameObject.SetActive(false);
        _signInView.Show(message);
        SelectFirst();
    }

    private void ShowSignUp()
    {
        if (IsBusy)
        {
            return;
        }

        _titleText.text = "회원가입";
        _signInView.gameObject.SetActive(false);
        _signUpView.Show();
        SelectFirst();
    }

    private void SelectFirst()
    {
        _selection.Change(transform, _signUpView.gameObject.activeSelf ? _signUpView.FirstInput : _signInView.FirstInput);
    }
}
