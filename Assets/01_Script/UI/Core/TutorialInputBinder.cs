using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

// 필수 안내(T01) 동안 강화만 받는다. 안내가 끝나면 막았던 입력을 다시 켠다.
public class TutorialInputBinder : MonoBehaviour
{
    private TutorialUseCase _tutorialUseCase;
    private EnhanceUseCase _enhanceUseCase;
    private InputGate _inputGate;
    private Behaviour[] _others;
    private bool _isBlocked;

    public void Initialize(
        TutorialUseCase tutorialUseCase, EnhanceUseCase enhanceUseCase, InputGate inputGate, params Behaviour[] others)
    {
        _tutorialUseCase = tutorialUseCase;
        _enhanceUseCase = enhanceUseCase;
        _inputGate = inputGate;
        _others = others;
    }

    // 안내 화면의 첫 강화 버튼이 부른다. Space와 빈 곳 클릭은 EnhanceInputView가 그대로 받는다.
    public void Strike()
    {
        StrikeAsync().Forget();
    }

    private void Update()
    {
        // 요청이나 연출로 입력이 잠긴 동안에는 둘 다 거짓이므로 막은 상태를 그대로 둔다.
        bool canChange = _isBlocked ? _tutorialUseCase.AllowsOtherInput : _tutorialUseCase.CanStrike;
        if (canChange)
        {
            _isBlocked = !_isBlocked;
            _inputGate.Set(this, _isBlocked, _others);
        }
    }

    private async UniTaskVoid StrikeAsync()
    {
        try
        {
            await _enhanceUseCase.ExecuteAsync();
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 요청 실패 안내와 로그인 화면 이동은 공통 화면이 맡는다.
            Debug.LogWarning(exception);
        }
    }
}
