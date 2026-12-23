using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageDetailPopup : MonoBehaviour
{
    [SerializeField] private StorageSlotView[] _slots;
    [SerializeField] private TMP_Text _description;
    [SerializeField] private Button _selectAll;
    [SerializeField] private Button _sell;
    [SerializeField] private Button _swap;
    [SerializeField] private Button _close;

    public void Initialize(Action<int> select, Action selectAll, Action sell, Action swap, Action close)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Initialize(i, select);
        }

        _selectAll.onClick.AddListener(() => selectAll());
        _sell.onClick.AddListener(() => sell());
        _swap.onClick.AddListener(() => swap());
        _close.onClick.AddListener(() => close());
    }

    public void Render(StorageViewModel view, IReadOnlyList<Guid> ids, SalePreview preview, Func<string, Sprite> sprite)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            EquipmentDisplay item = view.Items[i];
            _slots[i].Render(i, item, item != null && ids.Contains(item.InstanceId), sprite, selection: true);
        }

        _description.text = preview == null ? "장비를 선택하세요."
            : SaleMessage.GetEquipments(preview.Equipments) + "\n" + SaleMessage.GetReward(preview);
        if (preview != null && preview.Equipments.Any(item => item.Grade >= EquipmentGrade.Legendary))
        {
            _description.text += "\n전설 등급 이상 장비 포함";
        }
        _selectAll.interactable = view.Slots.BulkCandidates.Any();
        _swap.interactable = ids.Count == 1 && view.Slots.CanStore;
        _sell.interactable = preview != null && preview.ConfirmLevel != SaleConfirmLevel.Blocked;
        if (!string.IsNullOrEmpty(Message))
        {
            _description.text = Message + "\n" + _description.text;
        }
    }

    internal string Message { private get; set; }
}
