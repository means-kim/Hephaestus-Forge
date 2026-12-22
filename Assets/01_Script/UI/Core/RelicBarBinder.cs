using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

// 유물 화면과 판매·강화 입력이 서로를 막게 하고, 유물이 바뀌면 화면을 다시 그린다.
public class RelicBarBinder : MonoBehaviour
{
    [SerializeField] private RelicBarView _relicBarView;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private SellInputView _sellInputView;
    [SerializeField] private EnhanceInputView _enhanceInputView;
    [SerializeField] private InputActionReference _openAction;

    private GetSalePreviewUseCase _getSalePreviewUseCase;
    private GetShopViewUseCase _getShopViewUseCase;
    private GetEnhanceDisplayUseCase _getEnhanceDisplayUseCase;
    private EnhanceState _enhanceState;
    private bool _isSelling;

    public InputAction OpenAction => _openAction.action;

    public void Initialize(
        GetSalePreviewUseCase getSalePreviewUseCase, GetShopViewUseCase getShopViewUseCase,
        GetEnhanceDisplayUseCase getEnhanceDisplayUseCase)
    {
        _getSalePreviewUseCase = getSalePreviewUseCase;
        _getShopViewUseCase = getShopViewUseCase;
        _getEnhanceDisplayUseCase = getEnhanceDisplayUseCase;
        _getSalePreviewUseCase.Changed += OnSaleChanged;
        _getShopViewUseCase.Changed += Refresh;
        _getEnhanceDisplayUseCase.Changed += OnEnhanceChanged;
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
        _getEnhanceDisplayUseCase.Changed -= OnEnhanceChanged;
        _relicBarView.PopupChanged -= OnPopupChanged;
        OpenAction.Disable();
    }

    private void OnPopupChanged(bool isOpen)
    {
        _sellInputView.enabled = !isOpen;
        _enhanceInputView.enabled = !isOpen;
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

    // 강화 한 번이 끝나면 충전·성장·소멸한 유물과 콤보 효과를 반영한다.
    private void OnEnhanceChanged()
    {
        EnhanceState state = _getEnhanceDisplayUseCase.Execute().State;
        bool isFinished = state == EnhanceState.Cooldown && _enhanceState != state;
        _enhanceState = state;
        if (isFinished)
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        _relicBarView.RefreshAsync(_getEnhanceDisplayUseCase.Execute().Combo).Forget();
    }
}
