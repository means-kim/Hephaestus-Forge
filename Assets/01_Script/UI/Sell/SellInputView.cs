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

    public void Initialize(SellActiveEquipmentUseCase sellActiveEquipmentUseCase)
    {
        _sellActiveEquipmentUseCase = sellActiveEquipmentUseCase;
        _button.onClick.AddListener(Sell);
    }

    private void OnDestroy()
    {
        if (_button != null)
        {
            _button.onClick.RemoveListener(Sell);
        }
    }

    private void OnEnable()
    {
        _sellAction.action.performed += OnSellPerformed;
        _sellAction.action.Enable();
    }

    private void OnDisable()
    {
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
        // 다른 창이 열려 이 입력을 끈 동안에는 버튼도 막는다.
        if (!isActiveAndEnabled)
        {
            return;
        }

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
