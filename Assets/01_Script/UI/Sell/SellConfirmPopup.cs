using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 판매 전에 한 번 확인한다. 보관함의 개별·일괄 판매도 이 창을 쓴다. 투명한 배경이 다른 클릭을 막는다.
public class SellConfirmPopup : MonoBehaviour
{
    [SerializeField] private TMP_Text _equipmentText;
    [SerializeField] private TMP_Text _rewardText;
    [SerializeField] private TMP_Text _lostEffectText;
    [SerializeField] private TMP_Text _questionText;
    [SerializeField] private Button _sellButton;
    [SerializeField] private Button _cancelButton;

    private UniTaskCompletionSource<bool> _choice;

    public void Initialize()
    {
        _sellButton.onClick.AddListener(Confirm);
        _cancelButton.onClick.AddListener(Cancel);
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
    }

    public async UniTask<bool> ConfirmAsync(SalePreview preview)
    {
        if (_choice != null)
        {
            return false;
        }

        _equipmentText.text = SaleMessage.GetEquipments(preview.Equipments);
        _rewardText.text = SaleMessage.GetReward(preview);
        _lostEffectText.text = SaleMessage.GetLostEffects(preview.LostEffectIds);
        _lostEffectText.gameObject.SetActive(preview.LostEffectIds.Count > 0);
        _questionText.text = SaleMessage.GetQuestion(preview.ConfirmLevel, preview.Equipments.Count) + "\nEsc 취소";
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
