using UnityEngine;
using UnityEngine.EventSystems;

// 홀드 버튼과 같은 오브젝트에서 누르기 시작한 것과 중간에 그만둔 것을 분석에 알린다.
public class AnalyticsHoldRecorder : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    private RecordFinalChargeUseCase _recordFinalChargeUseCase;
    private HoldButtonView _holdButton;

    public void Initialize(RecordFinalChargeUseCase recordFinalChargeUseCase, HoldButtonView holdButton)
    {
        _recordFinalChargeUseCase = recordFinalChargeUseCase;
        _holdButton = holdButton;
        _holdButton.Completed += _recordFinalChargeUseCase.Complete;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _recordFinalChargeUseCase.Start();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _recordFinalChargeUseCase.Cancel();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _recordFinalChargeUseCase.Cancel();
    }

    private void OnDisable()
    {
        _recordFinalChargeUseCase?.Cancel();
    }

    private void OnDestroy()
    {
        if (_holdButton != null)
        {
            _holdButton.Completed -= _recordFinalChargeUseCase.Complete;
        }
    }
}
