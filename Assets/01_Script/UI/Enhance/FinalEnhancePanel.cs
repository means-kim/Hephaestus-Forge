using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// 99강에서 멈춘 장비에 최종 강화를 안내하고 홀드로만 도전하게 한다.
public class FinalEnhancePanel : MonoBehaviour
{
    [SerializeField] private TMP_Text _probabilityText;
    [SerializeField] private HoldButtonView _holdButton;

    private FinalEnhanceUseCase _finalEnhanceUseCase;
    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;

    public void Initialize(FinalEnhanceUseCase finalEnhanceUseCase, GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        _finalEnhanceUseCase = finalEnhanceUseCase;
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Show;
        _holdButton.Completed += () => ChallengeAsync().Forget();
        gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Changed -= Show;
        }
    }

    private void Show()
    {
        EnhanceDisplay display = _getEnhanceDisplayUseCase.Execute();
        bool isReady = display.State == EnhanceState.TargetReached && display.Preview != null;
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
