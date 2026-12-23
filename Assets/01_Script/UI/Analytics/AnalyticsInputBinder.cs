using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// 강화 입력과 단축키, 최종 강화 홀드를 분석에 알린다. 입력을 켜고 끄는 것과 처리는 각 화면이 한다.
// EnhanceInputView보다 먼저 실행해야 강화하기 전의 상태로 막혔는지 알 수 있다.
[DefaultExecutionOrder(-100)]
public class AnalyticsInputBinder : MonoBehaviour
{
    [SerializeField] private InputActionReference _enhanceAction;
    [SerializeField] private InputActionReference _sellAction;
    [SerializeField] private InputActionReference _relicAction;

    private RecordEnhanceInputUseCase _recordEnhanceInputUseCase;
    private RecordShortcutUseCase _recordShortcutUseCase;
    private bool _isKeyPressed;
    private bool _isPointerPressed;

    public void Initialize(
        RecordEnhanceInputUseCase recordEnhanceInputUseCase, RecordShortcutUseCase recordShortcutUseCase,
        RecordFinalChargeUseCase recordFinalChargeUseCase, FinalEnhancePanel finalEnhancePanel)
    {
        _recordEnhanceInputUseCase = recordEnhanceInputUseCase;
        _recordShortcutUseCase = recordShortcutUseCase;
        HoldButtonView holdButton = finalEnhancePanel.GetComponentInChildren<HoldButtonView>(true);
        holdButton.gameObject.AddComponent<AnalyticsHoldRecorder>().Initialize(recordFinalChargeUseCase, holdButton);
    }

    private void OnEnable()
    {
        _enhanceAction.action.performed += OnEnhance;
        // 화면은 performed에서 처리한다. 처리하기 전의 상태를 보려면 먼저 오는 started를 써야 한다.
        _sellAction.action.started += OnSell;
        _relicAction.action.started += OnRelic;
    }

    private void OnDisable()
    {
        _enhanceAction.action.performed -= OnEnhance;
        _sellAction.action.started -= OnSell;
        _relicAction.action.started -= OnRelic;
    }

    // EnhanceInputView와 같은 방법으로 한 프레임의 입력을 한 번으로 친다.
    private void Update()
    {
        bool isPointerValid = _isPointerPressed && !EventSystem.current.IsPointerOverGameObject();
        bool isKeyboard = _isKeyPressed;
        _isKeyPressed = false;
        _isPointerPressed = false;
        if (isKeyboard || isPointerValid)
        {
            _recordEnhanceInputUseCase?.Execute(isKeyboard);
        }
    }

    private void OnEnhance(InputAction.CallbackContext context)
    {
        if (context.control.device is Pointer)
        {
            _isPointerPressed = true;
        }
        else
        {
            _isKeyPressed = true;
        }
    }

    private void OnSell(InputAction.CallbackContext context)
    {
        _recordShortcutUseCase?.Execute("sell");
    }

    private void OnRelic(InputAction.CallbackContext context)
    {
        _recordShortcutUseCase?.Execute("relic");
    }
}
