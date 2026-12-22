using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 최소 로그인 화면
public class SignInView : MonoBehaviour
{
    [SerializeField] private TMP_InputField _emailInput;
    [SerializeField] private TMP_InputField _passwordInput;
    [SerializeField] private Button _signInButton;
    [SerializeField] private TMP_Text _messageText;

    private SignInUseCase _signInUseCase;

    public void Initialize(SignInUseCase signInUseCase)
    {
        _signInUseCase = signInUseCase;
        _signInButton.onClick.AddListener(() => SignInAsync().Forget());
    }

    private async UniTaskVoid SignInAsync()
    {
        _signInButton.interactable = false;
        _messageText.text = "Signing in...";
        try
        {
            string userId = await _signInUseCase.ExecuteAsync(_emailInput.text, _passwordInput.text);
            _messageText.text = $"RPC OK: {userId}";
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            _messageText.text = "Sign in failed";
        }
        finally
        {
            _signInButton.interactable = true;
        }
    }
}
