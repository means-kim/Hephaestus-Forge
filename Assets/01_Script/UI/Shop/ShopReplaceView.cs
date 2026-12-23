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

    private void Awake()
    {
        _confirm.onClick.AddListener(Confirm);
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
        _open = open;
        _buy = buy;
        _selected = null;
        gameObject.SetActive(true);
        _confirm.interactable = false;
        _detail.text = "교체할 유물을 선택하세요.";
        foreach (var button in _slots)
        {
            button.interactable = false;
            button.onClick.RemoveAllListeners();
        }

        foreach (var option in card.Choices)
        {
            var button = _slots[option.Move.Removed.SlotIndex];
            button.interactable = true;
            button.onClick.AddListener(() => Select(option));
        }
    }

    private void Select(ShopReplacement option)
    {
        // 회생 판정과 경고가 끝나기 전에는 확인 중인 교체 대상과 미리보기를 유지한다.
        if (!isActiveAndEnabled || !_open.CanInteract)
        {
            return;
        }
        var move = option.Move;
        _selected = option;
        _confirm.interactable = option.Missing == 0;
        _detail.text = $"{move.Removed.RelicId} 반환 {move.Refund} · 잔액 {option.Balance} · 초과 {option.Overflow}\n"
            + $"성공 보정 {move.Before.SuccessAdd:P1} → {move.After.SuccessAdd:P1} · 성장 손실 {move.LostGrowthBonus:P1}\n"
            + option.Synergy.Describe() + option.DescribeAmplification()
            + (option.Missing > 0 ? $"\n{option.Missing} 에테르 부족" : "");
    }
}
