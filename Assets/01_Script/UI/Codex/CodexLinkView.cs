using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CodexLinkView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private TMP_Text _tooltip;
    [SerializeField] private Image _icon;
    [SerializeField] private GameObject _tooltipPanel;
    internal Image Icon => _icon;
    private Action _navigate;

    private void Awake()
    {
        _button.onClick.AddListener(() => _navigate?.Invoke());
    }

    public void Show(CodexCard card, Action navigate)
    {
        _navigate = navigate;
        _label.text = $"{card.Number} {card.Name}";
        _tooltip.text = card.PreviewText();
        _tooltip.gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        ShowTooltip(true);
    }

    public void OnPointerExit(PointerEventData eventData) => HideTooltip();

    private void OnDisable() => HideTooltip();

    internal void HideTooltip()
    {
        if (_tooltip != null && _tooltip.gameObject.activeSelf)
        {
            ShowTooltip(false);
        }
    }

    private void ShowTooltip(bool visible)
    {
        _tooltip.gameObject.SetActive(visible);
        if (_tooltipPanel != null)
        {
            _tooltipPanel.SetActive(visible);
        }
    }
}
