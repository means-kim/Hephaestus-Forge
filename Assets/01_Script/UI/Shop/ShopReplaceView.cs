using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopReplaceView : MonoBehaviour
{
    [SerializeField] private Button[] _slots;
    [SerializeField] private Image[] _icons;
    [SerializeField] private GameObject[] _marks;
    [SerializeField] private TMP_Text _detail;
    [SerializeField] private Button _confirm;
    private Func<string, Sprite> _sprite;
    private OpenShopUseCase _open;
    private Action<ShopReplacement> _buy;
    private ShopReplacement _selected;
    private ShopReplacement[] _choices;
    private TMP_Text[] _labels;
    private TMP_Text _confirmLabel;
    private string _confirmText;
    private ScrollRect _scroll;

    internal void BindIcons(Func<string, Sprite> sprite) => _sprite = sprite;

    private void Awake()
    {
        _confirm.onClick.AddListener(Confirm);
        _confirmLabel = _confirm.GetComponentInChildren<TMP_Text>(true);
        if (_confirmLabel != null)
        {
            _confirmText = _confirmLabel.text;
        }
    }

    internal void SetWorking(bool working)
    {
        ShopButtonLabel.SetInteractable(_confirm, !working && _selected?.Missing == 0);
        foreach (var option in _choices)
        {
            _slots[option.Move.Removed.SlotIndex].interactable = !working;
        }
        if (_confirmLabel != null)
        {
            _confirmLabel.text = working ? "처리 중…" : ConfirmLabel(_selected, _confirmText);
        }
    }

    internal static string ConfirmLabel(ShopReplacement selected, string ready)
    {
        if (selected == null)
        {
            return "대상 선택 필요";
        }
        return selected.Missing > 0 ? $"{selected.Missing} 에테르 부족" : ready;
    }

    // 경고를 취소하면 같은 대상을 유지한다. 교체창을 새로 열 때는 포커스만 이동한다.
    internal void FocusTarget()
    {
        var target = _selected ?? Array.Find(_choices, option => option.Missing == 0);
        if (target != null)
        {
            _slots[target.Move.Removed.SlotIndex].Select();
        }
    }

    private void MarkTarget()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            _marks[i].SetActive(_selected?.Move.Removed.SlotIndex == i);
        }
    }

    // 그림을 찾지 못한 유물은 고를 수 있게 이름 대신 ID를 적는다.
    private void DrawIcons()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            var option = Array.Find(_choices, choice => choice.Move.Removed.SlotIndex == i);
            string key = option?.RemovedAssetKey;
            _icons[i].sprite = string.IsNullOrEmpty(key) ? null : _sprite?.Invoke(key);
            _icons[i].enabled = _icons[i].sprite != null;
            _labels[i].text = option == null ? "빈 칸" : RelicText.IconFallback(option.Move.Removed, _icons[i].enabled);
        }
    }

    internal void BindPressGuard(Func<bool> canPress)
    {
        ShopActionHint.Guard(_confirm, canPress);
        foreach (var slot in _slots)
        {
            ShopActionHint.Guard(slot, canPress);
        }
    }

    private void Confirm()
    {
        if (isActiveAndEnabled && _open.CanInteract && _selected?.Missing == 0)
        {
            _buy(_selected);
        }
    }

    public void Show(ShopCard card, OpenShopUseCase open, Action<ShopReplacement> buy)
    {
        _detail.enableAutoSizing = true;
        _open = open;
        _buy = buy;
        _selected = null;
        _choices = card.Choices;
        _labels ??= Array.ConvertAll(_slots, slot => slot.GetComponentInChildren<TMP_Text>(true));
        gameObject.SetActive(true);
        _detail.text = "교체할 유물을 선택하세요.";
        ResetScroll();
        foreach (var button in _slots)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        foreach (var option in card.Choices)
        {
            var button = _slots[option.Move.Removed.SlotIndex];
            button.onClick.AddListener(() => Select(option));
        }
        SetWorking(false);
        DrawIcons();
        MarkTarget();
        FocusTarget();
    }

    private void Select(ShopReplacement option)
    {
        // 회생 판정과 경고가 끝나기 전에는 확인 중인 교체 대상과 미리보기를 유지한다.
        if (!isActiveAndEnabled || !_open.CanInteract)
        {
            return;
        }
        bool changed = _selected != option;
        _selected = option;
        SetWorking(false);
        MarkTarget();
        _detail.text = option.Description();
        if (changed)
        {
            ResetScroll();
        }
    }

    // 이전 대상을 내려 읽던 위치와 남은 관성이 새 비교 내용에 이어지지 않게 한다.
    private void ResetScroll()
    {
        if (_scroll == null)
        {
            _scroll = _detail.GetComponentInParent<ScrollRect>(true);
        }
        if (_scroll != null)
        {
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1;
        }
    }
}
