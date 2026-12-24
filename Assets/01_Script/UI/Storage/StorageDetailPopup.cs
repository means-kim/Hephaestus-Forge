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
    [SerializeField] private Button _closeIcon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private GameObject _reward;
    [SerializeField] private TMP_Text _rewardLabel;
    [SerializeField] private TMP_Text _gold;
    [SerializeField] private TMP_Text _ether;
    [SerializeField] private GameObject _etherIcon;
    [SerializeField] private GameObject _allChecked;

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
        if (_closeIcon != null)
        {
            _closeIcon.onClick.AddListener(() => close());
        }
    }

    public static string CountLabel(StorageSlots slots) => $"보관함 {Count(slots)}";

    private static string Count(StorageSlots slots) => $"{5 - slots.EmptyCount}/5";

    // 하나면 등급·단계·이름, 여러 개면 개수를 쓴다.
    public static string NameLabel(IReadOnlyList<EquipmentDisplay> items)
    {
        if (items.Count == 0)
        {
            return "장비를 선택하세요.";
        }
        return items.Count == 1 ? $"{items[0].GradeName}  +{items[0].Level} {items[0].Name}" : $"장비 {items.Count}개 선택";
    }

    public static bool IsAllSelected(StorageSlots slots, IReadOnlyList<Guid> ids)
    {
        return slots.BulkCandidates.Any() && slots.BulkCandidates.All(ids.Contains);
    }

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
            _slots[i].Render(i, item, item != null && ids.Contains(item.InstanceId), sprite, selection: true, levelOnly: true);
        }

        if (_count != null)
        {
            _count.text = Count(view.Slots);
        }
        if (_item != null)
        {
            EquipmentDisplay selected = SelectedItem(view, ids);
            _item.sprite = selected == null ? null : sprite(selected.AssetKey);
            _item.enabled = _item.sprite != null;
        }

        IReadOnlyList<EquipmentDisplay> items = preview?.Equipments ?? Array.Empty<EquipmentDisplay>();
        _name.text = NameLabel(items);
        _name.color = items.Count == 1 && ColorUtility.TryParseHtmlString(items[0].GradeColorHex, out Color grade)
            ? grade : _count.color;
        RenderReward(preview);

        _description.text = StorageGuide.Detail(view, ids.Count, preview);
        _allChecked.SetActive(IsAllSelected(view.Slots, ids));
        _selectAll.interactable = view.Slots.BulkCandidates.Any();
        _swap.interactable = ids.Count == 1 && view.Slots.CanStore;
        _sell.interactable = preview != null && preview.ConfirmLevel != SaleConfirmLevel.Blocked;
        if (!string.IsNullOrEmpty(Message))
        {
            _description.text = Message + "\n" + _description.text;
        }
    }

    private void RenderReward(SalePreview preview)
    {
        _reward.SetActive(preview != null);
        if (preview == null)
        {
            return;
        }
        _rewardLabel.text = preview.Equipments.Count > 1 ? "판매가 합계" : "판매가";
        _gold.text = GoldFormatter.Format(preview.Gold);
        _ether.text = EtherFormatter.Format(preview.Ether);
        _ether.gameObject.SetActive(preview.Ether > 0);
        _etherIcon.SetActive(preview.Ether > 0);
    }

    internal string Message { private get; set; }
}
