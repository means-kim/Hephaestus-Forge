using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// 99강에서 멈춘 장비에 최종 강화를 안내하고 홀드로만 도전하게 한다.
public class FinalEnhancePanel : MonoBehaviour
{
    [SerializeField] private TMP_Text _probabilityText;
    [SerializeField] private HoldButtonView _holdButton;

    private Guid? _equipmentId;
    private FinalEnhanceUseCase _finalEnhanceUseCase;
    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;

    public void Initialize(FinalEnhanceUseCase finalEnhanceUseCase, GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        if (_getEnhanceDisplayUseCase != null)
        {
            _holdButton.CancelHold();
            Unsubscribe();
        }
        _finalEnhanceUseCase = finalEnhanceUseCase;
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Show;
        _getEnhanceDisplayUseCase.Restored += _holdButton.CancelHold;
        _holdButton.CanHold = () => _finalEnhanceUseCase.CanExecute;
        _holdButton.Completed += Challenge;
        Show();
    }

    private void Challenge() => ChallengeAsync().Forget();

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_holdButton != null)
        {
            _holdButton.Completed -= Challenge;
        }
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Restored -= _holdButton.CancelHold;
            _getEnhanceDisplayUseCase.Changed -= Show;
        }
    }

    private void Show()
    {
        EnhanceDisplay display = _getEnhanceDisplayUseCase.Execute();
        // +99에서 다른 +99로 바뀌면 패널이 열린 채여도 새로 눌러야 한다.
        if (_equipmentId.HasValue && _equipmentId != display.FinalEquipmentId)
        {
            _holdButton.CancelHold();
        }
        _equipmentId = display.FinalEquipmentId;
        bool isReady = _equipmentId.HasValue;
        gameObject.SetActive(isReady);
        if (isReady)
        {
            _probabilityText.text = EnhanceText.GetProbabilities(display.Breakdown.Final, true);
        }
    }

    private async UniTaskVoid ChallengeAsync()
    {
        try
        {
            await _finalEnhanceUseCase.ExecuteAsync();
        }
        catch (Exception exception) when (exception is RequestAbandonedException or AuthFailureException)
        {
            // 요청 실패 안내와 로그인 화면 이동은 공통 화면이 맡는다.
            Debug.LogWarning(exception);
        }
    }
}
