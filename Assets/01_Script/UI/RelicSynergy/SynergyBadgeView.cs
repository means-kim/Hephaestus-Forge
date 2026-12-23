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
        _frame.sprite = catalog.Get("UI04");
        _frame.type = Image.Type.Sliced;
        _icon.sprite = catalog.Get(rule.SynergyId);
        _icon.preserveAspect = true;
        _icon.color = hidden ? Color.black : Color.white;
        _name.text = hidden ? "???" : rule.Name;
        bool colored = ColorUtility.TryParseHtmlString(rule.ThemeColor, out var color);
        _name.color = !hidden && colored ? color : Color.white;
        if (_details != null)
        {
            _details.text = details ?? "";
        }

        gameObject.SetActive(true);
    }
}
