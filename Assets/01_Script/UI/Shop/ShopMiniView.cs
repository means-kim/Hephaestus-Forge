using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopMiniView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _border;
    [SerializeField] private TMP_Text _price;
    [SerializeField] private GameObject _locked;
    [SerializeField] private GameObject _candidate;
    [SerializeField] private GameObject _legendary;
    [SerializeField] private GameObject _fresh;
    [SerializeField] private TMP_Text _tooltip;
    [SerializeField] private Animator _pulse;
    private Func<string, Sprite> _sprite;
    private Func<string, RelicGradeDto> _grade;

    public void Bind(ShopPopupView popup, Func<string, Sprite> sprite, Func<string, RelicGradeDto> grade)
    {
        _button.onClick.AddListener(popup.Open);
        _sprite = sprite;
        _grade = grade;
        _tooltip.gameObject.SetActive(false);
    }

    public void Draw(ShopCard card, bool hasNew, bool autoRefresh)
    {
        var offer = new ShopMiniOffer(card, _grade(card.Relic.Grade), hasNew);
        _icon.sprite = _sprite(offer.AssetKey);
        _icon.enabled = _icon.sprite != null;
        if (ColorUtility.TryParseHtmlString(offer.Border, out var color))
        {
            _border.color = color;
        }
        _price.text = offer.Label;
        _locked.SetActive(offer.Locked);
        _candidate.SetActive(offer.Candidate);
        _legendary.SetActive(offer.Legendary);
        _fresh.SetActive(offer.Fresh);
        _tooltip.text = offer.Tooltip;
        if (autoRefresh && offer.Fresh)
        {
            _pulse.SetTrigger("AutoRefresh");
        }
    }

    public void OnPointerEnter(PointerEventData data) => _tooltip.gameObject.SetActive(true);
    public void OnPointerExit(PointerEventData data) => _tooltip.gameObject.SetActive(false);

    private void OnDisable()
    {
        if (_tooltip != null)
        {
            _tooltip.gameObject.SetActive(false);
        }
    }
}
