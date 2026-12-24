using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageDetailPopup : MonoBehaviour
{
    [SerializeField] private StorageSlotView[] _slots;
    [SerializeField] private TMP_Text _count;
    [SerializeField] private Image _item;
    [SerializeField] private TMP_Text _description;
    [SerializeField] private Button _selectAll;
    [SerializeField] private Button _sell;
    [SerializeField] private Button _swap;
    [SerializeField] private Button _close;

    public void Initialize(Action<int> select, Action selectAll, Action sell, Action swap, Action close,
        Func<bool> canPress = null)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _slots[i].Initialize(i, select);
        }

        _selectAll.onClick.AddListener(() => selectAll());
        _sell.onClick.AddListener(() => sell());
        _swap.onClick.AddListener(() => swap());
        StoragePressGuard.Bind(_sell, canPress);
        StoragePressGuard.Bind(_swap, canPress);
        _close.onClick.AddListener(() => close());
    }

    public static string CountLabel(StorageSlots slots) => $"보관함 {5 - slots.EmptyCount}/5";

    // 하나만 골랐을 때만 이미지를 보인다. 여러 개면 판매 합계만 표시한다.
    public static EquipmentDisplay SelectedItem(StorageViewModel view, IReadOnlyList<Guid> ids)
    {
        return ids.Count == 1 ? view.Items.FirstOrDefault(item => item?.InstanceId == ids[0]) : null;
    }

    public void Render(StorageViewModel view, IReadOnlyList<Guid> ids, SalePreview preview, Func<string, Sprite> sprite)
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            EquipmentDisplay item = view.Items[i];
            _slots[i].Render(i, item, item != null && ids.Contains(item.InstanceId), sprite, selection: true);
        }

        if (_count != null)
        {
            _count.text = CountLabel(view.Slots);
        }
        if (_item != null)
        {
            EquipmentDisplay selected = SelectedItem(view, ids);
            _item.sprite = selected == null ? null : sprite(selected.AssetKey);
            _item.enabled = _item.sprite != null;
        }

        _description.text = preview == null ? "장비를 선택하세요."
            : SaleMessage.GetEquipments(preview.Equipments) + "\n" + SaleMessage.GetReward(preview);
        if (preview != null && preview.Equipments.Any(item => item.Grade >= EquipmentGrade.Legendary))
        {
            _description.text += "\n전설 등급 이상 장비 포함";
        }
        _description.text += "\n" + StorageGuide.Detail(view, ids.Count, preview);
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
