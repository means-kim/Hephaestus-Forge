using UnityEngine;

// 포인터와 키보드를 구분해 추정하지 않고 버튼이 실제로 시작하거나 끝낸 홀드만 기록한다.
public class AnalyticsHoldRecorder : MonoBehaviour
{
    private RecordFinalChargeUseCase _recordFinalChargeUseCase;
    private HoldButtonView _holdButton;

    public void Initialize(RecordFinalChargeUseCase recordFinalChargeUseCase, HoldButtonView holdButton)
    {
        Disconnect();
        _recordFinalChargeUseCase = recordFinalChargeUseCase;
        _holdButton = holdButton;
        _holdButton.HoldStarted += _recordFinalChargeUseCase.Start;
        _holdButton.HoldCanceled += _recordFinalChargeUseCase.Cancel;
        _holdButton.Completed += _recordFinalChargeUseCase.Complete;
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_holdButton != null)
        {
            _holdButton.HoldStarted -= _recordFinalChargeUseCase.Start;
            _holdButton.HoldCanceled -= _recordFinalChargeUseCase.Cancel;
            _holdButton.Completed -= _recordFinalChargeUseCase.Complete;
        }
    }
}
