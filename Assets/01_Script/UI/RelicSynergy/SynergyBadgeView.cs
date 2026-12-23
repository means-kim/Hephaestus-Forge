using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SynergyBadgeView : MonoBehaviour
{
    [SerializeField] private Image _frame;
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _details;

    public void Show(SynergyVisualCatalog catalog, SynergyDto rule, bool hidden, string details = null)
    {
        if (_frame != null)
        {
            _frame.sprite = catalog != null ? catalog.Get("UI04") : null;
            _frame.enabled = _frame.sprite != null;
            _frame.type = Image.Type.Sliced;
        }
        if (_icon != null)
        {
            _icon.sprite = catalog != null ? catalog.Get(rule.SynergyId) : null;
            _icon.enabled = _icon.sprite != null;
            _icon.preserveAspect = true;
            _icon.color = hidden ? Color.black : Color.white;
        }
        if (_name != null)
        {
            _name.text = hidden ? "???" : rule.Name;
            bool colored = ColorUtility.TryParseHtmlString(rule.ThemeColor, out var color);
            _name.color = !hidden && colored ? color : Color.white;
        }
        if (_details != null)
        {
            _details.text = details ?? "";
        }

        gameObject.SetActive(true);
    }
}
