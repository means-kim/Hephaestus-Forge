using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 6가지 결과의 확률을 기본, 유물, 시너지, 버프, 최종 순서로 보여 준다. 열어 둔 채 강화할 수 있다.
public class ProbabilityDetailPopup : MonoBehaviour
{
    [SerializeField] private Button _openButton;
    [SerializeField] private Button _closeButton;
    [SerializeField] private TMP_Text _breakdownText;

    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;

    public void Initialize(GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        Unsubscribe();
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Show;
        _openButton.onClick.AddListener(Toggle);
        _closeButton.onClick.AddListener(Close);
        gameObject.SetActive(false);
    }

    private void Close() => gameObject.SetActive(false);

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_openButton != null)
        {
            _openButton.onClick.RemoveListener(Toggle);
        }
        if (_closeButton != null)
        {
            _closeButton.onClick.RemoveListener(Close);
        }
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Changed -= Show;
        }
    }

    private void Toggle()
    {
        gameObject.SetActive(!gameObject.activeSelf);
        Show();
    }

    private void Show()
    {
        ProbabilityBreakdown breakdown = _getEnhanceDisplayUseCase.Execute().Breakdown;
        if (breakdown == null)
        {
            gameObject.SetActive(false);
        }

        if (gameObject.activeSelf)
        {
            _breakdownText.text = EnhanceText.GetBreakdown(breakdown);
        }
    }
}
