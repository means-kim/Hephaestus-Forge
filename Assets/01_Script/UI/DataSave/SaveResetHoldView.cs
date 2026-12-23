using UnityEngine;
using UnityEngine.EventSystems;

// 초기화 버튼 자체에 붙인다. 경고창을 연 클릭과 새로 시작한 홀드를 구분한다.
public class SaveResetHoldView : MonoBehaviour, IPointerDownHandler, IPointerExitHandler, IPointerUpHandler
{
    private SaveScreenUseCase _actions;
    private int? _pointer;
    private bool _blocked;

    public void Initialize(SaveScreenUseCase actions) => _actions = actions;

    public void SetBlocked(bool blocked)
    {
        _blocked = blocked;
        if (blocked)
        {
            StopHold();
        }
    }

    public void OnPointerDown(PointerEventData data)
    {
        if (_blocked || !isActiveAndEnabled)
        {
            return;
        }
        if (data.button != PointerEventData.InputButton.Left || _pointer.HasValue)
        {
            return;
        }
        if (_actions?.State == SaveScreenState.Warning)
        {
            _actions.BeginHold();
            if (_actions.State == SaveScreenState.Holding)
            {
                _pointer = data.pointerId;
            }
        }
    }

    public void OnPointerExit(PointerEventData data) => End(data);
    public void OnPointerUp(PointerEventData data) => End(data);

    private void End(PointerEventData data)
    {
        if (_pointer == data.pointerId)
        {
            StopHold();
        }
    }

    public void StopHold()
    {
        _pointer = null;
        _actions?.Release();
    }

    private void OnDisable() => StopHold();
}
