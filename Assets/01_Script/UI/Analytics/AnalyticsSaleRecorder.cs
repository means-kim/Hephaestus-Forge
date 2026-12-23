using UnityEngine;

// 개별·일괄 판매가 공유하는 확인창은 취소한 프레임에 다시 열릴 수 있다.
public class AnalyticsSaleRecorder : MonoBehaviour
{
    private const string ScreenId = "sell_confirm";
    private RecordScreenUseCase _screen;

    public void Initialize(RecordScreenUseCase screen)
    {
        _screen = screen;
        if (isActiveAndEnabled)
        {
            _screen.Open(ScreenId);
        }
    }

    private void OnEnable() => _screen?.Open(ScreenId);

    private void OnDisable() => _screen?.Close(ScreenId);
}
