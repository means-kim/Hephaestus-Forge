using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

// 유물 화면과 판매 입력이 서로를 막게 하고, 유물이 바뀌면 화면을 다시 그린다.
public class RelicBarBinder : MonoBehaviour
{
    [SerializeField] private RelicBarView _relicBarView;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private SellInputView _sellInputView;
    [SerializeField] private InputActionReference _openAction;

    private GetSalePreviewUseCase _getSalePreviewUseCase;
    private GetShopViewUseCase _getShopViewUseCase;
    private bool _isSelling;

    public InputAction OpenAction => _openAction.action;

    public void Initialize(GetSalePreviewUseCase getSalePreviewUseCase, GetShopViewUseCase getShopViewUseCase)
    {
        _getSalePreviewUseCase = getSalePreviewUseCase;
        _getShopViewUseCase = getShopViewUseCase;
        _getSalePreviewUseCase.Changed += OnSaleChanged;
        _getShopViewUseCase.Changed += Refresh;
        _relicBarView.PopupChanged += OnPopupChanged;
        OpenAction.Enable();
    }

    private void OnDestroy()
    {
        if (_getSalePreviewUseCase == null)
        {
            return;
        }

        _getSalePreviewUseCase.Changed -= OnSaleChanged;
        _getShopViewUseCase.Changed -= Refresh;
        _relicBarView.PopupChanged -= OnPopupChanged;
        OpenAction.Disable();
    }

    private void OnPopupChanged(bool isOpen)
    {
        _sellInputView.enabled = !isOpen;
    }

    // 판매 확인과 연출 중에는 유물을 열거나 옮기지 못한다. 끝나면 소모된 유물을 반영한다.
    private void OnSaleChanged()
    {
        bool isSelling = _getSalePreviewUseCase.IsSelling;
        if (isSelling == _isSelling)
        {
            return;
        }

        _isSelling = isSelling;
        _relicBarView.enabled = !isSelling;
        _canvasGroup.blocksRaycasts = !isSelling;
        if (!isSelling)
        {
            Refresh();
        }
    }

    // 콤보는 강화 RPC에서 서버 값을 받으면 넘긴다. 그때까지는 0으로 계산한다.
    private void Refresh()
    {
        _relicBarView.RefreshAsync(0).Forget();
    }
}
