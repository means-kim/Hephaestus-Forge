using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopCardView : MonoBehaviour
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
    [SerializeField] private TMP_Text _description;
    [SerializeField] private TMP_Text _purchaseLabel;
    [SerializeField] private TMP_Text _lockLabel;
    [SerializeField] private Button _purchase;
    [SerializeField] private Button _toggle;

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

    public void Show(ShopCard card)
    {
        _description.text = card.Description();
        _purchaseLabel.text = card.State switch
        {
            ShopPurchaseState.Available => "구매",
            ShopPurchaseState.ReplaceAvailable => "교체 구매",
            ShopPurchaseState.Purchased => "구매 완료",
            ShopPurchaseState.InsufficientEther => $"{card.Missing} 에테르 부족",
            _ => "구매 불가"
        };
        _purchase.interactable = card.State == ShopPurchaseState.Available || card.State == ShopPurchaseState.ReplaceAvailable;
        _toggle.interactable = !card.Slot.IsPurchased;
        _lockLabel.text = card.Slot.IsLocked ? "잠금 해제" : "잠금";
        _synergyGlow.SetActive(card.HighlightSynergy);
        _synergyIcon.SetActive(card.HighlightSynergy);
    }
}
