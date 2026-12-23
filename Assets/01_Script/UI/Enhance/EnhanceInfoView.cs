using TMPro;
using UnityEngine;

// 다음 강화의 비용과 확률, 콤보와 목표를 보여 준다. 단계와 이름은 장비 이름표가 맡는다.
public class EnhanceInfoView : MonoBehaviour
{
    [SerializeField] private TMP_Text _costText;
    [SerializeField] private TMP_Text _probabilityText;
    [SerializeField] private TMP_Text _comboText;
    [SerializeField] private GameObject _comboFrame;
    [SerializeField] private GameObject _laurel;
    [SerializeField] private TMP_Text _targetText;
    [SerializeField] private Color _normalColor = Color.white;
    [SerializeField] private Color _shortageColor = new Color32(0xF0, 0x32, 0x54, 0xFF);

    private readonly ForgeArtLayer _frameArt = new();
    private readonly ForgeArtLayer _laurelArt = new();
    private GameFeelArtCatalog _art;
    private int _tier;
    private bool _hasCombo;

    public void SetComboArt(GameFeelArtCatalog art)
    {
        _art = art;
        DrawComboArt();
    }

    private void DrawComboArt()
    {
        if (_comboText == null)
        {
            return;
        }

        var anchor = _comboText.rectTransform;
        _frameArt.Draw(anchor, _hasCombo ? _art?.Find("UI26") : null, 0);
        _laurelArt.Draw(anchor, _tier == ComboTier.Platinum ? _art?.Find("UI27") : null, 0);
    }

    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;

    public void Initialize(GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        Unsubscribe();
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Show;
        Show();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Changed -= Show;
        }
    }

    private void Show()
    {
        EnhanceDisplay display = _getEnhanceDisplayUseCase.Execute();
        gameObject.SetActive(display.Preview != null);
        if (display.Preview == null)
        {
            return;
        }

        _costText.text = EnhanceText.GetCost(display.Preview);
        if (display.MissingGold is long missing)
        {
            _costText.text += $" ({GoldFormatter.Format(missing)} 부족)";
        }
        _costText.color = display.Preview.IsAffordable ? _normalColor : _shortageColor;
        _probabilityText.text = EnhanceText.GetProbabilities(display.Breakdown.Final, display.Preview.IsFinal);
        _comboText.text = EnhanceText.GetCombo(display.Combo);
        _comboText.color = EnhanceText.ComboColor(display.ComboTier);
        _hasCombo = display.Combo > 0;
        _tier = display.ComboTier;
        DrawComboArt();
        if (_comboFrame != null)
        {
            _comboFrame.SetActive(display.Combo > 0);
        }

        if (_laurel != null)
        {
            _laurel.SetActive(display.ComboTier == ComboTier.Platinum);
        }
        _targetText.text = EnhanceText.GetTarget(display.TargetLevel);
    }
}
