using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 선택한 유물과 관련된 시너지 하나의 진행 상태와, 그 시너지를 이루는 장착 칸을 잇는 선을 표시한다.
public class SynergyFocusView : MonoBehaviour
{
    private static readonly Color Active = new Color32(148, 228, 176, 255);
    private static readonly Color Inactive = new Color32(196, 176, 186, 255);

    [SerializeField] private Image _icon;
    [SerializeField] private TMP_Text _name;
    // 표시할 시너지가 없을 때만 상태 줄 가운데에 보인다.
    [SerializeField] private TMP_Text _empty;
    [SerializeField] private TMP_Text _progress;
    [SerializeField] private TMP_Text _state;
    // 노드는 칸마다 하나, 선은 이웃한 두 칸 사이마다 하나다.
    [SerializeField] private RawImage[] _nodes;
    [SerializeField] private RawImage[] _links;

    public void Show(SynergyVisualCatalog catalog, SynergyStatus status, SynergyDto rule, UserRelicDto[] slots)
    {
        bool found = status != null;
        _icon.sprite = found ? catalog.Get(rule.SynergyId) : null;
        _icon.enabled = _icon.sprite != null;
        _name.text = found ? rule.Name : "";
        _empty.enabled = !found;
        bool colored = ColorUtility.TryParseHtmlString(rule?.ThemeColor ?? "", out var color);
        _name.color = colored ? color : Inactive;
        _progress.text = found ? $"{status.OwnedCount}/{rule.RequiredRelicIds.Length}" : "";
        bool active = found && status.IsActive;
        string state = active ? "활성" : "비활성";
        _state.text = found ? state : "";
        _state.color = active ? Active : Inactive;
        ShowBond(SynergyDisplay.BondSlots(rule, slots));
    }

    private void ShowBond(int[] bonded)
    {
        for (int i = 0; i < _nodes.Length; i++)
        {
            _nodes[i].enabled = Array.IndexOf(bonded, i) >= 0;
        }
        for (int i = 0; i < _links.Length; i++)
        {
            _links[i].enabled = bonded.Any(slot => slot <= i) && bonded.Any(slot => slot > i);
        }
    }
}
