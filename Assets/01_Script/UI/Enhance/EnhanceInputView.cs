using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 좌클릭과 Space로 강화한다. 같은 프레임의 입력은 한 번으로 치고, 누르고 있는 동안에는 반복하지 않는다.
public class EnhanceInputView : MonoBehaviour
{
    [SerializeField] private InputActionReference _enhanceAction;

    [SerializeField] private BuffEffectView _buffEffect;

    private EnhanceUseCase _enhanceUseCase;
    private bool _isKeyPressed;
    private bool _isPointerPressed;
    private bool _pressedDuringEffect;
    private (int Session, Guid? EquipmentId) _inputTarget;

    public void Initialize(EnhanceUseCase enhanceUseCase)
    {
        ClearInput();
        _enhanceUseCase = enhanceUseCase;
    }

    private void OnEnable()
    {
        _enhanceAction.action.performed += OnPerformed;
        _enhanceAction.action.Enable();
    }

    private void OnDisable()
    {
        if (_enhanceAction != null && _enhanceAction.action != null)
        {
            _enhanceAction.action.performed -= OnPerformed;
            _enhanceAction.action.Disable();
        }
        ClearInput();
    }

    // UI 위인지는 입력 콜백 안에서 정확히 알 수 없어 프레임마다 확인한다.
    private void Update()
    {
        if (!_isKeyPressed && !_isPointerPressed)
        {
            return;
        }
        if (_inputTarget != _enhanceUseCase.InputTarget)
        {
            ClearInput();
            return;
        }
        bool isPointerValid = _isPointerPressed && !EventSystem.current.IsPointerOverGameObject();
        bool isPressed = _isKeyPressed || isPointerValid;
        bool duringEffect = _pressedDuringEffect;
        ClearInput();
        if (!isPressed || _buffEffect?.ConsumeEnhanceInput() == true)
        {
            return;
        }
        if (!duringEffect)
        {
            EnhanceAsync().Forget();
        }
    }

    private void OnPerformed(InputAction.CallbackContext context)
    {
        CaptureInput(context.control.device is Pointer);
    }

    private void CaptureInput(bool pointer)
    {
        bool playing = _buffEffect != null && _buffEffect.IsPlaying;
        // 입력 콜백과 Update 사이에 응답·쿨다운이 끝나도 대기 입력을 넘기지 않는다.
        if (_enhanceUseCase == null || (!playing && !_enhanceUseCase.CanReceiveInput))
        {
            return;
        }
        // 같은 프레임에 계정이나 활성 검이 바뀌면 이전 클릭과 새 키 입력을 합치지 않는다.
        if (_inputTarget != _enhanceUseCase.InputTarget)
        {
            ClearInput();
            _inputTarget = _enhanceUseCase.InputTarget;
        }
        // 연출의 마지막 Update가 먼저 실행되더라도 이 입력은 강화하지 않는다.
        _pressedDuringEffect |= playing;
        if (pointer)
        {
            _isPointerPressed = true;
        }
        else
        {
            _isKeyPressed = true;
        }
    }

    private void ClearInput()
    {
        _isKeyPressed = false;
        _isPointerPressed = false;
        _pressedDuringEffect = false;
    }

    private async UniTaskVoid EnhanceAsync()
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
