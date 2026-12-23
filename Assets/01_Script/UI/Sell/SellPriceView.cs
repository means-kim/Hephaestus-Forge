using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 판매 버튼에 현재 확정 판매가를 보여 준다. 골드가 부족하면 버튼을 강조한다.
public class SellPriceView : MonoBehaviour
{
    [SerializeField] private TMP_Text _priceText;
    [SerializeField] private Button _button;
    [SerializeField] private GameObject _highlight;

    private GetSalePreviewUseCase _getSalePreviewUseCase;

    public void Initialize(GetSalePreviewUseCase getSalePreviewUseCase)
    {
        Unsubscribe();
        _getSalePreviewUseCase = getSalePreviewUseCase;
        _getSalePreviewUseCase.Changed += Show;
        Show();
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getSalePreviewUseCase != null)
        {
            _getSalePreviewUseCase.Changed -= Show;
        }
    }

    private void Show()
    {
        SalePreview preview = _getSalePreviewUseCase.Execute();
        gameObject.SetActive(preview != null);
        if (preview == null)
        {
            return;
        }

        _priceText.text = GoldFormatter.Format(preview.Gold);
        _button.interactable = !_getSalePreviewUseCase.IsSelling && preview.ConfirmLevel != SaleConfirmLevel.Blocked;
        _highlight.SetActive(_getSalePreviewUseCase.IsGoldShort);
    }
}
