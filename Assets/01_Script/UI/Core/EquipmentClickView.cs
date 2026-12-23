using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;

// 끌 수 있는 장비는 UI라서 EnhanceInputView가 클릭을 받지 못한다. 끌지 않고 놓은 클릭으로 강화한다.
public class EquipmentClickView : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    [SerializeField] private EnhanceInputView _enhanceInputView;
    [SerializeField] private BuffEffectView _buffEffectView;

    private EnhanceUseCase _enhanceUseCase;
    private RecordEnhanceInputUseCase _recordEnhanceInputUseCase;
    private Func<bool> _canReceiveInput;
    private bool _pressedDuringEffect;

    public void Initialize(
        EnhanceUseCase enhanceUseCase, RecordEnhanceInputUseCase recordEnhanceInputUseCase, Func<bool> canReceiveInput)
    {
        _enhanceUseCase = enhanceUseCase;
        _recordEnhanceInputUseCase = recordEnhanceInputUseCase;
        _canReceiveInput = canReceiveInput;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _pressedDuringEffect = _buffEffectView.IsPlaying;
        // 응답 대기 중 누른 장비를 응답 뒤에 놓아도 강화하지 않는다. 축복 건너뛰기는 유지한다.
        if (!_pressedDuringEffect && _canReceiveInput?.Invoke() != true)
        {
            eventData.eligibleForClick = false;
        }
    }

    // 끌기 시작한 클릭은 StorageDragController가 취소해 여기로 오지 않는다.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!_enhanceInputView.isActiveAndEnabled || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        // 막힌 입력인지는 강화하기 전의 상태로 기록한다.
        _recordEnhanceInputUseCase.Execute(false);
        if (_buffEffectView.ConsumeEnhanceInput() || _pressedDuringEffect)
        {
            return;
        }

        EnhanceAsync().Forget();
    }

    private async UniTaskVoid EnhanceAsync()
    {
        try
        {
            await _enhanceUseCase.ExecuteAsync();
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 요청 실패 안내와 로그인 화면 이동은 공통 화면이 맡는다.
            Debug.LogWarning(exception);
        }
    }
}
