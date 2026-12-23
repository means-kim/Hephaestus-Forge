using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 정해진 시간 동안 누르고 있어야 실행되는 버튼. 떼거나 벗어나면 처음부터 다시 누른다.
public class HoldButtonView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    // 원문 §12.5와 확정본 §1의 최종 강화 홀드 시간
    private const float HoldSeconds = 1.5f;

    [SerializeField] private Image _fill;

    // 프레임마다 반올림한 오차가 누적돼 완료가 한 프레임 늦어지지 않게 한다.
    private double _elapsed;
    private bool _isHeld;
    private bool _focused = true;
    private bool _paused;

    public event Action Completed;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        if (!_focused || _paused)
        {
            return;
        }

        _isHeld = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
        {
            ResetProgress();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        ResetProgress();
    }

    // 메뉴·ESC 등 외부 중단은 단순 해제와 달리 도전 버튼의 선택도 지운다.
    public void CancelHold()
    {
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

    private void Update() => Advance(Time.unscaledDeltaTime);

    private void Advance(float deltaTime)
    {
        if (!_isHeld)
        {
            return;
        }

        _elapsed += deltaTime;
        float elapsed = (float)_elapsed;
        _fill.fillAmount = elapsed / HoldSeconds;
        if (elapsed >= HoldSeconds)
        {
            ResetProgress();
            Completed?.Invoke();
        }
    }

    private void ResetProgress()
    {
        _isHeld = false;
        _elapsed = 0;
        if (_fill != null)
        {
            _fill.fillAmount = 0;
        }
    }
}
