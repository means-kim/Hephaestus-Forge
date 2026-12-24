using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageFullPopup : MonoBehaviour
{
    [SerializeField] private StorageSlotView[] _slots = Array.Empty<StorageSlotView>();
    [SerializeField] private TMP_Text _description;
    [SerializeField] private Button _swap;
    [SerializeField] private Button _sellAndStore;
    [SerializeField] private Button _cancel;

    public void Initialize(Action<int> select, Action swap, Action sellAndStore, Action cancel,
        Func<bool> canPress = null)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Initialize(i, select);
        }
        _swap.onClick.AddListener(() => swap());
        _sellAndStore.onClick.AddListener(() => sellAndStore());
        StoragePressGuard.Bind(_swap, canPress);
        StoragePressGuard.Bind(_sellAndStore, canPress);
        _cancel.onClick.AddListener(() => cancel());
    }

    public void Render(StorageViewModel view, int selected, SalePreview preview, Func<string, Sprite> sprite)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Render(i, view.Items[i], i == selected, sprite, selection: true);
        }
        _swap.interactable = selected >= 0 && view.Slots.CanStore;
        _sellAndStore.interactable = _swap.interactable && preview != null && preview.ConfirmLevel != SaleConfirmLevel.Blocked;
        if (_description != null)
        {
            _description.text = preview == null ? "보관함이 가득 찼습니다. 교체하거나 판매할 장비를 선택하세요."
                : SaleMessage.GetEquipments(preview.Equipments) + "\n판매 후 보관 시 " + SaleMessage.GetReward(preview);
            _description.text = StorageDetailPopup.CountLabel(view.Slots) + "\n" + _description.text
                + "\n" + StorageGuide.Full(view, preview);
            if (!string.IsNullOrEmpty(Message))
            {
                _description.text = Message + "\n" + _description.text;
            }
        }
    }

    internal string Message { private get; set; }
}
