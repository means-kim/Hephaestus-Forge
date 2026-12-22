using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopCardView : MonoBehaviour
{
    [SerializeField] private TMP_Text _description;
    [SerializeField] private TMP_Text _purchaseLabel;
    [SerializeField] private TMP_Text _lockLabel;
    [SerializeField] private Button _purchase;
    [SerializeField] private Button _toggle;
    [SerializeField] private TMP_Text _mini;

    public void Bind(Action purchase, Action toggle)
    {
        _purchase.onClick.AddListener(() => purchase());
        _toggle.onClick.AddListener(() => toggle());
    }

    public void Show(ShopCard card)
    {
        var relic = card.Relic;
        string synergy = card.Candidates.Length == 0 ? "" : "\n시너지 후보 " + string.Join(", ", card.Candidates);
        _description.text = $"{relic.Name} · {relic.Price} 에테르\n{relic.EffectText}{synergy}";
        _mini.text = card.Slot.IsPurchased ? "구매 완료" : (card.Slot.IsLocked ? "잠금 " : "") + relic.Name;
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
    }
}
