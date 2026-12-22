using TMPro;
using UnityEngine;

// 보유 에테르를 연출 없이 바로 표시한다.
public class EtherView : MonoBehaviour
{
    [SerializeField] private TMP_Text _etherText;

    private GetCurrencyDisplayUseCase _getCurrencyDisplayUseCase;

    public void Initialize(GetCurrencyDisplayUseCase getCurrencyDisplayUseCase)
    {
        _getCurrencyDisplayUseCase = getCurrencyDisplayUseCase;
        _getCurrencyDisplayUseCase.Changed += Show;
    }

    private void OnDestroy()
    {
        if (_getCurrencyDisplayUseCase != null)
        {
            _getCurrencyDisplayUseCase.Changed -= Show;
        }
    }

    private void Show(CurrencyDisplay display)
    {
        _etherText.text = display.EtherText;
        gameObject.SetActive(true);
    }
}
