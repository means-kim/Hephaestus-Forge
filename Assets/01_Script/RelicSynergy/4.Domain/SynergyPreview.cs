using System.Collections.Generic;
using System.Linq;

public class SynergyPreview
{
    // 판정과 거래에는 ID를 쓰고, 화면에는 이 이름을 보여 준다.
    public IReadOnlyDictionary<string, string> Names { get; set; }
    public string[] Activated { get; set; }
    public string[] Maintained { get; set; }
    public string[] Deactivated { get; set; }

    public string Describe()
    {
        return $"완성 {List(Activated)} / 유지 {List(Maintained)} / 해제 {List(Deactivated)}";
    }

    private string List(string[] ids)
    {
        return ids.Length > 0 ? string.Join(", ", ids.Select(NameOf)) : "없음";
    }

    private string NameOf(string id)
    {
        string name = null;
        Names?.TryGetValue(id, out name);
        return string.IsNullOrWhiteSpace(name) ? "알 수 없는 시너지" : name;
    }
}
