using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ShopMiniView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Button _button;
    [SerializeField] private ShopProductView _mini;
    [SerializeField] private ShopProductView _full;
    [SerializeField] private TMP_Text _price;
    [SerializeField] private GameObject _candidate;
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
        // 상세 설명 아래에 갱신 정보를 붙여도 아이콘 쪽으로 늘어나지 않게 한다.
        var rect = _tooltip.rectTransform;
        rect.anchoredPosition += Vector2.up * (rect.rect.height * (1f - rect.pivot.y));
        rect.pivot = new Vector2(rect.pivot.x, 1f);
        rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rect.rect.height + 76f);
        _tooltip.raycastTarget = false;
        _tooltip.gameObject.SetActive(false);
    }

    public void Draw(ShopCard card, bool hasNew, bool autoRefresh, string refreshInfo)
    {
        var offer = new ShopMiniOffer(card, _grade(card.Relic.Grade), hasNew);
        var sprite = _sprite(offer.AssetKey);
        _mini.Draw(offer, sprite);
        _full.Draw(offer, sprite);
        _price.text = offer.Label;
        _candidate.SetActive(offer.Candidate);
        _fresh.SetActive(offer.Fresh);
        _tooltip.text = $"{offer.Tooltip}\n{refreshInfo}";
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
