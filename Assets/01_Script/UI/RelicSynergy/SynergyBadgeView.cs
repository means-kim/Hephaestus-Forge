using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SynergyBadgeView : MonoBehaviour
{
    [SerializeField] private Image _frame;
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _details;

    // 완성 배지는 상세 칸 없이 이름 칸 하나를 사용한다. HUD와 관리 목록의 배치는 유지한다.
    public void ShowCompletion(SynergyVisualCatalog catalog, SynergyDto rule, SynergyChangeDto change)
    {
        Show(catalog, rule, false);
        if (_name != null)
        {
            _name.textWrappingMode = TextWrappingModes.Normal;
            _name.enableAutoSizing = true;
            _name.fontSizeMax = 26f;
            _name.text = SynergyDisplay.CompletionText(rule, change);
        }
    }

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
