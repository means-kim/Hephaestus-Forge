using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopMiniView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private ShopProductView _mini;
    [SerializeField] private ShopProductView _full;
    [SerializeField] private TMP_Text _price;
    [SerializeField] private GameObject _candidate;
    [SerializeField] private GameObject _fresh;
    [SerializeField] private TMP_Text _tooltip;
    [SerializeField] private Animator _pulse;
    private Image _priceBack;
    private Image _tooltipBack;
    private Func<string, Sprite> _sprite;
    private Func<string, RelicGradeDto> _grade;

    public void Bind(ShopPopupView popup, Func<string, Sprite> sprite, Func<string, RelicGradeDto> grade)
    {
        _button.onClick.AddListener(popup.Open);
        _sprite = sprite;
        _grade = grade;
        // 상세 설명 아래에 갱신 정보를 붙여도 아이콘 쪽으로 늘어나지 않게 한다.
        var rect = _tooltip.rectTransform;
        rect.anchoredPosition += Vector2.up * (rect.rect.height * (1f - rect.pivot.y));
        rect.pivot = new Vector2(rect.pivot.x, 1f);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rect.rect.height + 136f);
        _tooltip.verticalAlignment = VerticalAlignmentOptions.Top;
        _tooltip.raycastTarget = false;
        _tooltipBack = CreateBack(rect, "TooltipBack");
        ShowTooltip(false);
    }

    public void Draw(ShopCard card, bool hasNew, bool autoRefresh, string refreshInfo)
    {
        var offer = new ShopMiniOffer(card, _grade(card.Relic.Grade), hasNew);
        var sprite = _sprite(offer.AssetKey);
        _mini.Draw(offer, sprite);
        _full.Draw(offer, sprite);
        _price.text = offer.Label;
        ShowPriceBack(offer.Short);
        _candidate.SetActive(offer.Candidate);
        _fresh.SetActive(offer.Fresh);
        _tooltip.text = $"{offer.Tooltip}\n{refreshInfo}";
        if (_tooltip.gameObject.activeSelf)
        {
            FitTooltipBack();
        }
        if (autoRefresh && offer.Fresh)
        {
            _pulse.SetTrigger("AutoRefresh");
        }
    }

    // 갈색 상품판 위의 빨간 가격은 대비가 2.2:1이라 부족할 때만 글자 뒤에 어두운 판을 깐다.
    private void ShowPriceBack(bool visible)
    {
        var price = _price.rectTransform;
        if (_priceBack == null)
        {
            if (!visible)
            {
                return;
            }
            _priceBack = CreateBack(price, "PriceBack");
        }
        _priceBack.enabled = visible;
        // 양옆 금색 테두리를 덮지 않도록 글자 폭에 맞춘다.
        float width = Mathf.Min(_price.preferredWidth + 8f, price.rect.width);
        _priceBack.rectTransform.sizeDelta = new Vector2(width, 28f);
    }

    private static Image CreateBack(RectTransform text, string name)
    {
        var back = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        back.raycastTarget = false;
        back.color = new Color(0.07f, 0.04f, 0.09f, 0.88f);
        var rect = back.rectTransform;
        rect.SetParent(text.parent, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = text.anchorMin;
        rect.anchorMax = text.anchorMax;
        rect.pivot = text.pivot;
        rect.anchoredPosition = text.anchoredPosition;
        return back;
    }

    private void ShowTooltip(bool visible)
    {
        _tooltip.gameObject.SetActive(visible);
        if (_tooltipBack == null)
        {
            return;
        }
        _tooltipBack.gameObject.SetActive(visible);
        if (visible)
        {
            FitTooltipBack();
        }
    }

    // 상품마다 줄 수가 달라 실제 글자 높이에 맞춘다. 화면 끝과 상품판에 닿지 않도록 여백은 6만 둔다.
    private void FitTooltipBack()
    {
        _tooltip.ForceMeshUpdate();
        var text = _tooltip.rectTransform;
        var bounds = _tooltip.textBounds;
        var back = _tooltipBack.rectTransform;
        back.anchoredPosition = text.anchoredPosition + new Vector2(0f, bounds.max.y + 6f);
        back.sizeDelta = new Vector2(text.rect.width + 12f, bounds.size.y + 12f);
    }

    public void OnPointerEnter(PointerEventData data) => ShowTooltip(true);
    public void OnPointerExit(PointerEventData data) => ShowTooltip(false);

    private void OnDisable()
    {
        if (_tooltip != null)
        {
            ShowTooltip(false);
        }
    }
}
