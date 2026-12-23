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
    private RectTransform _comboBackdrop;
    private GameFeelArtCatalog _art;
    private int _tier;
    private bool _hasCombo;

    // 결과 연출이 콤보 강조를 겹쳐 그릴 글자
    public TMP_Text ComboLabel => _comboText;

    // 교체, 판매나 실패로 콤보가 사라졌다.
    public event System.Action ComboClosed;

    // 회차에 다시 들어왔다.
    public event System.Action Restored;

    public void SetComboArt(GameFeelArtCatalog art)
    {
        _art = art;
        DrawComboArt();
    }

    private void DrawComboArt()
    {
        if (_comboText == null || !_hasCombo || _art == null)
        {
            _frameArt.Hide();
            _laurelArt.Hide();
            return;
        }

        var anchor = _comboText.rectTransform;
        // 텍스트 자식은 글자 위에 그려진다. 같은 부모의 바로 앞 순서에 장식을 한 번만 만든다.
        if (_comboBackdrop == null)
        {
            var backdrop = new GameObject("ComboBackdrop", typeof(RectTransform));
            backdrop.layer = anchor.gameObject.layer;
            _comboBackdrop = (RectTransform)backdrop.transform;
            _comboBackdrop.SetParent(anchor.parent, false);
            _comboBackdrop.SetSiblingIndex(anchor.GetSiblingIndex());
        }
        _comboBackdrop.anchorMin = anchor.anchorMin;
        _comboBackdrop.anchorMax = anchor.anchorMax;
        _comboBackdrop.anchoredPosition = anchor.anchoredPosition;
        _comboBackdrop.localScale = anchor.localScale;

        // UI26은 가운데 2/3가 비어 있다. 자릿수가 바뀌어도 양쪽에 6씩 여백을 둔다.
        float width = _comboText.preferredWidth + 12;
        float height = _comboText.fontSize;
        _frameArt.Draw(_comboBackdrop, _art.Find("UI26"), 0, size: new Vector2(width * 1.5f, height * 2));
        _laurelArt.Draw(_comboBackdrop, _tier == ComboTier.Platinum ? _art.Find("UI27") : null, 0,
            size: new Vector2(width * 1.75f, height * 2.5f));
    }

    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;

    public void Initialize(GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        Unsubscribe();
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getEnhanceDisplayUseCase.Changed += Show;
        _getEnhanceDisplayUseCase.Restored += NotifyRestored;
        Show();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getEnhanceDisplayUseCase != null)
        {
            _getEnhanceDisplayUseCase.Changed -= Show;
            _getEnhanceDisplayUseCase.Restored -= NotifyRestored;
        }
    }

    private void NotifyRestored() => Restored?.Invoke();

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
        bool closed = _hasCombo && display.Combo == 0;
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
        if (closed)
        {
            ComboClosed?.Invoke();
        }
    }
}
