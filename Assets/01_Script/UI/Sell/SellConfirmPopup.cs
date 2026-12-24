using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 판매 전에 한 번 확인한다. 보관함의 개별·일괄 판매도 이 창을 쓴다. 투명한 배경이 다른 클릭을 막는다.
public class SellConfirmPopup : MonoBehaviour
{
    // 경고처럼 여러 줄인 문구는 작게 적어 창 안에 모두 담는다.
    private const float QuestionSize = 50f;
    private const float WarningSize = 28f;

    [SerializeField] private Image _icon;
    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private TMP_Text _equipmentText;
    [SerializeField] private TMP_Text _rewardText;
    [SerializeField] private GameObject _ether;
    [SerializeField] private TMP_Text _etherText;
    [SerializeField] private TMP_Text _lostEffectText;
    [SerializeField] private TMP_Text _questionText;
    [SerializeField] private Button _sellButton;
    [SerializeField] private Button _cancelButton;
    [SerializeField] private Button _closeButton;

    private UniTaskCompletionSource<bool> _choice;

    public void Initialize()
    {
        _sellButton.onClick.AddListener(Confirm);
        _cancelButton.onClick.AddListener(Cancel);
        _closeButton.onClick.AddListener(Cancel);
    }

    private void Confirm() => Choose(true);

    private void Cancel() => Choose(false);

    private void OnDestroy()
    {
        if (_sellButton != null)
        {
            _sellButton.onClick.RemoveListener(Confirm);
        }
        if (_cancelButton != null)
        {
            _cancelButton.onClick.RemoveListener(Cancel);
        }
        if (_closeButton != null)
        {
            _closeButton.onClick.RemoveListener(Cancel);
        }
    }

    public async UniTask<bool> ConfirmAsync(SalePreview preview)
    {
        if (_choice != null)
        {
            return false;
        }

        Render(preview);
        _choice = new UniTaskCompletionSource<bool>();
        gameObject.SetActive(true);
        // 직전에 누른 판매 버튼이 선택된 채로 키보드 입력을 받지 않게 한다.
        EventSystem.current?.SetSelectedGameObject(null);
        if (!isActiveAndEnabled)
        {
            Choose(false);
        }
        bool isConfirmed = await _choice.Task;
        gameObject.SetActive(false);
        _choice = null;
        return isConfirmed;
    }

    private void Render(SalePreview preview)
    {
        // 여러 개를 팔 때는 한 장비의 그림만 보이면 오해하므로 그림 없이 목록만 적는다.
        bool isSingle = preview.Equipments.Count == 1;
        _icon.gameObject.SetActive(isSingle);
        if (isSingle)
        {
            _icon.sprite = _catalog.GetSprite(preview.Equipments[0].AssetKey);
        }
        _equipmentText.alignment = isSingle ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        _equipmentText.text = SaleMessage.GetColoredEquipments(preview.Equipments);
        _rewardText.text = GoldFormatter.Format(preview.Gold);
        _etherText.text = EtherFormatter.Format(preview.Ether);
        _ether.SetActive(preview.Ether > 0);
        _lostEffectText.text = SaleMessage.GetLostEffects(preview.LostEffectIds);
        _lostEffectText.gameObject.SetActive(preview.LostEffectIds.Count > 0);
        _questionText.text = SaleMessage.GetQuestion(preview.ConfirmLevel, preview.Equipments.Count);
        _questionText.fontSize = _questionText.text.Contains('\n') ? WarningSize : QuestionSize;
    }

    // 판매가 확인 대기에 멈춰 있지 않게 취소로 끝낸다.
    private void OnDisable()
    {
        Choose(false);
    }

    private void Choose(bool isConfirmed)
    {
        _choice?.TrySetResult(isConfirmed);
    }
}
