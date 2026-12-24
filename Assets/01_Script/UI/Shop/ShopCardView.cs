using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopCardView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private Image _back;

    internal Image PrepareBack()
    {
        if (_back != null || _gameFeelArt == null)
        {
            return _back;
        }
        var sprite = _gameFeelArt.Find("UI28")?.FrameAt(0);
        if (sprite == null)
        {
            return null;
        }
        var node = new GameObject("UI28", typeof(RectTransform));
        node.transform.SetParent(transform, false);
        _back = node.AddComponent<Image>();
        _back.sprite = sprite;
        _back.raycastTarget = false;
        _back.enabled = false;
        var rect = _back.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;
        return _back;
    }

    [SerializeField] private GameObject _synergyGlow;
    [SerializeField] private GameObject _synergyIcon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _description;
    [SerializeField] private TMP_Text _purchaseLabel;
    [SerializeField] private TMP_Text _price;
    [SerializeField] private GameObject _priceIcon;
    [SerializeField] private Button _purchase;
    [SerializeField] private Button _toggle;
    [SerializeField] private Image _frame;
    [Tooltip("일반, 희귀, 전설 순서")]
    [SerializeField] private Sprite[] _frames;
    [SerializeField] private Sprite _buySprite;
    [SerializeField] private Sprite _replaceSprite;
    [SerializeField] private Sprite _lockedSprite;
    [SerializeField] private Sprite _unlockedSprite;
    private ShopCard _card;
    private long _version;
    private string _relicId;
    private Outline _hover;
    private bool _busy;

    internal void BindHints(Action<string> show, Func<bool> canPress)
    {
        var image = GetComponent<Image>();
        if (image != null)
        {
            image.raycastTarget = true;
            _hover = gameObject.AddComponent<Outline>();
            _hover.effectColor = new Color(1f, 0.79f, 0.32f, 0.9f);
            _hover.effectDistance = new Vector2(3f, -3f);
            _hover.enabled = false;
        }
        ShopActionHint.Bind(_purchase, show, () => PurchaseHint(_card), canPress);
        ShopActionHint.Bind(_toggle, show, () => LockHint(_card), canPress);
    }

    internal static int MinimumMissing(ShopCard card) =>
        card.Choices.Length == 0 ? card.Missing : card.Choices.Min(option => option.Missing);

    internal static string PurchaseHint(ShopCard card)
    {
        string name = card.Relic.Name;
        if (card.State == ShopPurchaseState.InsufficientEther && card.Choices.Length > 0)
        {
            return $"{name} · 가격 {card.Relic.Price} 에테르 · 교체해도 최소 {MinimumMissing(card)} 에테르 부족";
        }
        return card.State switch
        {
            ShopPurchaseState.Purchased => $"{name} · 이미 구매한 상품입니다.",
            ShopPurchaseState.Unavailable => $"{name} · 이미 장착한 유물입니다.",
            ShopPurchaseState.InsufficientEther => $"{name} · 가격 {card.Relic.Price} 에테르 · {card.Missing} 에테르 부족",
            ShopPurchaseState.ReplaceAvailable => $"{name} · 교체할 유물을 선택해 반환량과 구매 비용을 확인하세요.",
            _ => $"{name} · {card.Relic.Price} 에테르로 구매해 빈 슬롯에 장착합니다."
        };
    }

    internal void FocusPurchase()
    {
        if (_purchase.isActiveAndEnabled && _purchase.IsInteractable())
        {
            _purchase.Select();
        }
    }

    internal static string LockHint(ShopCard card)
    {
        if (card.Slot.IsPurchased)
        {
            return "이미 구매한 상품은 잠글 수 없습니다.";
        }
        return card.Slot.IsLocked ? "잠금 해제 · 다음 갱신부터 이 상품도 바뀝니다."
            : "무료 잠금 · 갱신해도 한 상품을 유지합니다. 기존 잠금은 해제됩니다.";
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (_hover != null && !_busy)
        {
            _hover.enabled = true;
        }
    }

    public void OnPointerExit(PointerEventData data) => ClearHover();
    private void OnDisable() => ClearHover();

    internal void ClearHover()
    {
        if (_hover != null)
        {
            _hover.enabled = false;
        }
    }

    internal void SetBusy(bool busy)
    {
        _busy = busy;
        ClearHover();
        ShopButtonLabel.SetInteractable(_purchase, !busy && _card.CanBuy);
        _toggle.interactable = !busy && !_card.Slot.IsPurchased;
    }

    public void Bind(Action purchase, Action toggle, Action shortage = null)
    {
        // 가격 줄과 시너지 안내가 함께 들어가도 설명이 구매 버튼까지 넘치지 않게 한다.
        if (!_description.enableAutoSizing)
        {
            _description.fontSizeMax = _description.fontSize;
            _description.enableAutoSizing = true;
        }
        _purchase.onClick.AddListener(() => purchase());
        if (shortage != null)
        {
            ShopShortageView.Bind(_purchase, shortage);
        }
        _toggle.onClick.AddListener(() => toggle());
    }

    public void Show(ShopCard card, long version = 0)
    {
        if (_version != version || _relicId != card.Slot.RelicId)
        {
            _purchase.GetComponent<ShopActionHint>()?.CancelPress();
            _toggle.GetComponent<ShopActionHint>()?.CancelPress();
        }
        _version = version;
        _relicId = card.Slot.RelicId;
        _card = card;
        _name.text = card.Relic.Name;
        _description.text = card.Description();
        _price.text = card.Relic.Price.ToString();
        _price.gameObject.SetActive(card.CanBuy);
        _priceIcon.SetActive(card.CanBuy);
        _purchase.image.sprite = card.State == ShopPurchaseState.ReplaceAvailable ? _replaceSprite : _buySprite;
        _toggle.image.sprite = card.Slot.IsLocked ? _lockedSprite : _unlockedSprite;
        _frame.sprite = card.Relic.Grade switch
        {
            "legendary" => _frames[2],
            "rare" => _frames[1],
            _ => _frames[0]
        };
        _purchaseLabel.text = card.State switch
        {
            ShopPurchaseState.Available => "구매",
            ShopPurchaseState.ReplaceAvailable => "교체 구매",
            ShopPurchaseState.Purchased => "구매 완료",
            ShopPurchaseState.InsufficientEther => $"{MinimumMissing(card)} 에테르 부족",
            _ => "이미 장착 중"
        };
        SetBusy(_busy);
        _synergyGlow.SetActive(card.HighlightSynergy);
        _synergyIcon.SetActive(card.HighlightSynergy);
    }
}
