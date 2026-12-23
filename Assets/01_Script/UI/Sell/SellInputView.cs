using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 판매 버튼과 F키로 활성 장비를 판다. 진행 중에 들어온 입력은 버린다.
public class SellInputView : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private InputActionReference _sellAction;
    [SerializeField] private SellConfirmPopup _confirmPopup;

    private SellActiveEquipmentUseCase _sellActiveEquipmentUseCase;
    private SellButtonPressGuard _pressGuard;
    private int _lastSellFrame = -1;

    public void Initialize(SellActiveEquipmentUseCase sellActiveEquipmentUseCase)
    {
        _sellActiveEquipmentUseCase = sellActiveEquipmentUseCase;
        // 실제 버튼은 입력 뷰와 다른 오브젝트에 있어 포인터를 버튼에서 직접 받는다.
        _pressGuard = _button.GetComponent<SellButtonPressGuard>();
        if (_pressGuard == null)
        {
            _pressGuard = _button.gameObject.AddComponent<SellButtonPressGuard>();
        }
        _pressGuard.Initialize(() => isActiveAndEnabled && _button.IsInteractable()
            ? _sellActiveEquipmentUseCase.InputTarget : null);
        _button.onClick.RemoveListener(Sell);
        _button.onClick.AddListener(Sell);
    }

    private void OnDestroy()
    {
        if (_pressGuard != null)
        {
            _pressGuard.Initialize(null);
        }
        if (_button != null)
        {
            _button.onClick.RemoveListener(Sell);
        }
    }

    private void OnEnable()
    {
        if (_sellAction == null || _sellAction.action == null)
        {
            return;
        }
        _sellAction.action.performed += OnSellPerformed;
        _sellAction.action.Enable();
    }

    private void OnDisable()
    {
        if (_pressGuard != null)
        {
            _pressGuard.Cancel();
        }
        if (_sellAction != null && _sellAction.action != null)
        {
            _sellAction.action.performed -= OnSellPerformed;
            _sellAction.action.Disable();
        }
    }

    private void OnSellPerformed(InputAction.CallbackContext context)
    {
        Sell();
    }

    private void Sell()
    {
        if (!isActiveAndEnabled || _sellActiveEquipmentUseCase == null)
        {
            return;
        }
        if (!_button.isActiveAndEnabled || !_button.IsInteractable())
        {
            return;
        }

        // 즉시 거절돼도 같은 프레임의 F키와 버튼은 한 번만 처리한다.
        int frame = Time.frameCount;
        if (_lastSellFrame == frame)
        {
            return;
        }
        _lastSellFrame = frame;
        SellAsync().Forget();
    }

    private async UniTaskVoid SellAsync()
    {
        try
        {
            await _sellActiveEquipmentUseCase.ExecuteAsync(_confirmPopup.ConfirmAsync);
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 요청 실패 안내와 로그인 화면 이동은 공통 화면이 맡는다.
            Debug.LogWarning(exception);
        }
    }
}
