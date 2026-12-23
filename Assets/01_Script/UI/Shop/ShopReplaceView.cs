using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopReplaceView : MonoBehaviour
{
    [SerializeField] private Button[] _slots;
    [SerializeField] private TMP_Text _detail;
    [SerializeField] private Button _confirm;
    private OpenShopUseCase _open;
    private Action<ShopReplacement> _buy;
    private ShopReplacement _selected;
    private ShopReplacement[] _choices;
    private TMP_Text _confirmLabel;
    private string _confirmText;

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
        _confirm.interactable = !working && _selected?.Missing == 0;
        foreach (var option in _choices)
        {
            _slots[option.Move.Removed.SlotIndex].interactable = !working;
        }
        if (_confirmLabel != null)
        {
            _confirmLabel.text = working ? "처리 중…" : _confirmText;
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
        gameObject.SetActive(true);
        _detail.text = "교체할 유물을 선택하세요.";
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
    }

    private void Select(ShopReplacement option)
    {
        // 회생 판정과 경고가 끝나기 전에는 확인 중인 교체 대상과 미리보기를 유지한다.
        if (!isActiveAndEnabled || !_open.CanInteract)
        {
            return;
        }
        _selected = option;
        _confirm.interactable = option.Missing == 0;
        _detail.text = option.Description();
    }
}
