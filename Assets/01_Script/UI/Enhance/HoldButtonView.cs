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

    private float _elapsed;
    private bool _isHeld;

    public event Action Completed;

    public void OnPointerDown(PointerEventData eventData)
    {
        _isHeld = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Cancel();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Cancel();
    }

    private void OnDisable()
    {
        Cancel();
    }

    private void Update()
    {
        if (!_isHeld)
        {
            return;
        }

        _elapsed += Time.unscaledDeltaTime;
        _fill.fillAmount = _elapsed / HoldSeconds;
        if (_elapsed >= HoldSeconds)
        {
            Cancel();
            Completed?.Invoke();
        }
    }

    private void Cancel()
    {
        _isHeld = false;
        _elapsed = 0;
        _fill.fillAmount = 0;
    }
}
