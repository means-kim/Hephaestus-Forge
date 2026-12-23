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
    private (int Pointer, int Session, Guid? EquipmentId)? _press;

    public void Initialize(
        EnhanceUseCase enhanceUseCase, RecordEnhanceInputUseCase recordEnhanceInputUseCase, Func<bool> canReceiveInput)
    {
        _enhanceUseCase = enhanceUseCase;
        _recordEnhanceInputUseCase = recordEnhanceInputUseCase;
        _canReceiveInput = canReceiveInput;
        _press = null;
    }

    private void OnDisable() => _press = null;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        _press = null;
        _pressedDuringEffect = _buffEffectView.IsPlaying;
        // 응답 대기 중 누른 장비를 응답 뒤에 놓아도 강화하지 않는다. 축복 건너뛰기는 유지한다.
        if (!_pressedDuringEffect && _canReceiveInput?.Invoke() != true)
        {
            eventData.eligibleForClick = false;
            return;
        }
        if (_enhanceUseCase != null)
        {
            var target = _enhanceUseCase.InputTarget;
            _press = (eventData.pointerId, target.Session, target.EquipmentId);
        }
    }

    // 끌기 시작한 클릭은 StorageDragController가 취소해 여기로 오지 않는다.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (!_enhanceInputView.isActiveAndEnabled || eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        // 같은 단계의 검으로 바뀌더라도 이전 클릭을 기록하거나 새 연출을 건너뛰지 않는다.
        if (_press is not { } press || press.Pointer != eventData.pointerId)
        {
            return;
        }
        _press = null;
        if ((press.Session, press.EquipmentId) != _enhanceUseCase.InputTarget)
        {
            eventData.eligibleForClick = false;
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
