using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SynergyBadgeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image _frame;
    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_Text _details;

    private RelicBarView _bar;
    private string[] _required;
    private string _tooltip;
    private bool _hovered;

    // 활성 HUD만 유물 관리로 연결한다. 목록의 실루엣과 연출용 배지는 입력을 받지 않는다.
    internal void BindRelated(RelicBarView bar, SynergyDto rule, string details)
    {
        if (_bar != bar)
        {
            EndHover();
        }
        _bar = bar;
        _required = rule.RequiredRelicIds;
        _tooltip = $"{rule.Name}   ·   [R] 유물 관리\n{details}";
        if (_frame != null)
        {
            _frame.raycastTarget = bar != null;
        }
        if (_hovered && bar != null)
        {
            bar.ShowRelated(_required, _tooltip);
        }
    }

    internal void ClearRelated()
    {
        EndHover();
        _bar = null;
        _required = null;
        _tooltip = null;
        if (_frame != null)
        {
            _frame.raycastTarget = false;
        }
    }

    public void OnPointerEnter(PointerEventData data)
    {
        if (_bar != null && !_hovered)
        {
            _hovered = true;
            _bar.RelatedTooltipChanged += RefreshTooltip;
            RefreshTooltip();
        }
    }

    // 잠금 해제 뒤에도 구성 유물을 다시 확인한 경우에만 표시한다.
    private void RefreshTooltip() => _bar.ShowRelated(_required, _tooltip);

    public void OnPointerExit(PointerEventData data) => EndHover();

    private void EndHover()
    {
        if (_hovered && _bar != null)
        {
            _bar.RelatedTooltipChanged -= RefreshTooltip;
            _bar.HideTooltip();
        }
        _hovered = false;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (_bar != null && data.button == PointerEventData.InputButton.Left)
        {
            _bar.ShowRelated(_required, null);
        }
    }

    private void OnDisable() => EndHover();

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
