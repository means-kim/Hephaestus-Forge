using UnityEngine;
using UnityEngine.UI;

// 축소 상품과 팝업 카드의 아이콘 상태를 같은 상품으로 갱신한다.
public class ShopProductView : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private Image _border;
    [SerializeField] private Material _grayscale;
    [SerializeField] private GameObject _soldStamp;
    [SerializeField] private GameObject _lockDecoration;
    [SerializeField] private GameObject _legendaryGlow;
    private Material _original;
    private bool _initialized;

    public void Draw(ShopMiniOffer offer, Sprite sprite)
    {
        if (!_initialized)
        {
            _original = _icon.material;
            _initialized = true;
        }
        _icon.sprite = sprite;
        _icon.enabled = sprite != null;
        if (offer.Purchased && _grayscale == null)
        {
            _grayscale = Resources.Load<Material>("ShopSoldIcon");
        }
        _icon.material = offer.Purchased ? _grayscale : _original;
        _border.color = ColorUtility.TryParseHtmlString(offer.Border, out var color) ? color : Color.white;
        _soldStamp.SetActive(offer.Purchased);
        _lockDecoration.SetActive(offer.Locked);
        _legendaryGlow.SetActive(offer.Legendary);
    }
}
