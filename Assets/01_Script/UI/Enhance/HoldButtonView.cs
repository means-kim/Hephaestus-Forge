using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// 정해진 시간 동안 누르고 있어야 실행되는 버튼. 떼거나 벗어나면 처음부터 다시 누른다.
[DefaultExecutionOrder(100)]
public class HoldButtonView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler
{
    // 원문 §12.5와 확정본 §1의 최종 강화 홀드 시간
    private const float HoldSeconds = 1.5f;

    [SerializeField] private Image _fill;

    // 프레임마다 반올림한 오차가 누적돼 완료가 한 프레임 늦어지지 않게 한다.
    private double _elapsed;
    private int? _pointerId;
    private bool _keyboard;
    private bool _waitForRelease = true;
    private bool _entering;
    private InputAction _enhance;
    private bool _focused = true;
    private bool _paused;

    // 다른 요청이나 창이 막는 동안에는 새 홀드를 받지 않고 진행 중인 홀드도 취소한다.
    public Func<bool> CanHold { get; set; }

    public event Action HoldStarted;
    public event Action HoldCanceled;
    public event Action Completed;

    private bool Holding => _keyboard || _pointerId.HasValue;
    private bool Visible => _focused && !_paused;
    private bool Allowed => CanHold?.Invoke() != false;
    private bool Available => isActiveAndEnabled && !_entering;
    public bool IsSelected => isActiveAndEnabled && EventSystem.current?.currentSelectedGameObject == gameObject;
    public bool IsHolding => Holding;
    public bool CanStart => Available && Allowed;
    public bool HasPendingInput => Holding || IsSelected;

    private void OnEnable()
    {
        _enhance = InputSystem.actions?.FindAction("Player/Enhance");
        _waitForRelease = true;
    }

    public void SetEntering(bool entering)
    {
        _entering = entering;
        if (entering)
        {
            CancelHold();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!Available || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        if (!Visible || Holding)
        {
            return;
        }

        if (_waitForRelease && SpaceDown(out _))
        {
            return;
        }
        if (!Allowed)
        {
            return;
        }
        EventSystem.current?.SetSelectedGameObject(gameObject);
        _pointerId = eventData.pointerId;
        HoldStarted?.Invoke();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_pointerId == eventData.pointerId && eventData.button == PointerEventData.InputButton.Left)
        {
            ResetProgress();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (_pointerId == eventData.pointerId)
        {
            ResetProgress();
        }
    }

    public void OnSelect(BaseEventData eventData)
    {
        // 선택 전에 이미 누른 Space는 선택만으로 새 홀드가 되지 않는다.
        _waitForRelease = SpaceDown(out _);
    }

    public void OnDeselect(BaseEventData eventData) => ResetProgress();

    // 메뉴·ESC 등 외부 중단은 단순 해제와 달리 도전 버튼의 선택도 지운다.
    public void CancelHold()
    {
        _waitForRelease = true;
        ResetProgress();
        EventSystem system = EventSystem.current;
        if (system != null && system.currentSelectedGameObject == gameObject)
        {
            system.SetSelectedGameObject(null);
        }
    }

    private void OnDisable() => CancelHold();

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        if (!focused)
        {
            CancelHold();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        if (paused)
        {
            CancelHold();
        }
    }

    // 창과 ESC가 Update에서 먼저 취소하고, 최종 도전 화면은 이 뒤에 게이지를 읽는다.
    private void Update()
    {
        CancelBlocked();
        bool held = SpaceDown(out bool pressed);
        ReadSpace(IsSelected, held, pressed);
        Advance(Time.unscaledDeltaTime);
    }

    // 막힌 사이에 채운 시간을 풀린 뒤의 도전으로 이어 가지 않는다.
    private void CancelBlocked()
    {
        if (Holding && !Allowed)
        {
            CancelHold();
        }
    }

    private bool SpaceDown(out bool pressed)
    {
        pressed = false;
        if (_enhance == null)
        {
            return false;
        }
        foreach (var control in _enhance.controls)
        {
            if (control is KeyControl key && key.keyCode == Key.Space)
            {
                pressed |= key.wasPressedThisFrame;
                if (key.isPressed)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void ReadSpace(bool selected, bool held, bool pressed)
    {
        if (!Available || !Visible)
        {
            return;
        }
        if (!held)
        {
            _waitForRelease = false;
        }
        bool keepKey = selected && held;
        if (_keyboard && !keepKey)
        {
            ResetProgress();
        }
        if (_waitForRelease || Holding)
        {
            return;
        }
        if (!Allowed)
        {
            return;
        }
        if (keepKey && pressed)
        {
            _keyboard = true;
            HoldStarted?.Invoke();
        }
    }

    private void Advance(float deltaTime)
    {
        if (!Holding)
        {
            return;
        }

        _elapsed += deltaTime;
        float elapsed = (float)_elapsed;
        _fill.fillAmount = elapsed / HoldSeconds;
        if (elapsed >= HoldSeconds)
        {
            ResetProgress(true);
            Completed?.Invoke();
        }
    }

    private void ResetProgress(bool completed = false)
    {
        bool canceled = Holding && !completed;
        _keyboard = false;
        _pointerId = null;
        _elapsed = 0;
        if (_fill != null)
        {
            _fill.fillAmount = 0;
        }
        if (canceled)
        {
            HoldCanceled?.Invoke();
        }
    }
}
