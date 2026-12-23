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
    private string _latest;

    private void Awake()
    {
        if (_catalog != null)
        {
            _catalog.Apply(_icon, CommonUiArt.Ether);
        }
    }

    public void Initialize(GetCurrencyDisplayUseCase getCurrencyDisplayUseCase)
    {
        if (_getCurrencyDisplayUseCase == getCurrencyDisplayUseCase)
        {
            return;
        }

        Unsubscribe();
        _latest = null;
        Draw();
        _getCurrencyDisplayUseCase = getCurrencyDisplayUseCase;
        _getCurrencyDisplayUseCase.Changed += Show;
        if (_getCurrencyDisplayUseCase.TryGetCurrent(out var display))
        {
            Show(display);
        }
    }

    private void OnEnable() => Draw();

    private void Draw()
    {
        if (_etherText != null)
        {
            _etherText.text = _latest ?? "";
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getCurrencyDisplayUseCase != null)
        {
            _getCurrencyDisplayUseCase.Changed -= Show;
        }
    }

    private void Show(CurrencyDisplay display)
    {
        bool first = _latest == null;
        _latest = display.EtherText;
        if (first)
        {
            gameObject.SetActive(true);
        }

        if (isActiveAndEnabled)
        {
            Draw();
        }
    }
}
