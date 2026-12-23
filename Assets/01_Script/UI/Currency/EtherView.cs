using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 보유 에테르를 연출 없이 바로 표시한다.
public class EtherView : MonoBehaviour
{
    [SerializeField] private TMP_Text _etherText;
    [SerializeField] private Image _icon;
    [SerializeField] private CommonUiCatalog _catalog;

    private GetCurrencyDisplayUseCase _getCurrencyDisplayUseCase;

    private void Awake()
    {
        if (_catalog != null)
        {
            _catalog.Apply(_icon, CommonUiArt.Ether);
        }
    }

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
