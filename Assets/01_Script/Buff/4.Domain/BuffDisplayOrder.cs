using System.Collections.Generic;
using System.Linq;

// 버프 슬롯의 표시 순서를 정한다.
public static class BuffDisplayOrder
{
    // 대성공 보장 → 성공 보장 → 무료 → 시간 → 횟수 → 장비 귀속 → 조건
    private static readonly string[][] Groups =
    {
        new[] { "SB04" },
        new[] { "B05" },
        new[] { "SB02", "R12" },
        new[] { "B02" },
        new[] { "B01", "B03", "SB01", "SB03" },
        new[] { "B04", "B07" },
        new[] { "B06", "B08" }
    };

    private static readonly Dictionary<string, int> Priorities = Groups
        .SelectMany((ids, priority) => ids.Select(id => (id, priority)))
        .ToDictionary(item => item.id, item => item.priority);

    // 순위가 같으면 먼저 얻은 것이 앞에 온다.
    public static List<BuffStateDto> Sort(IEnumerable<BuffStateDto> buffs)
    {
        return buffs.OrderBy(buff => Priorities[buff.SourceId]).ThenBy(buff => buff.AcquiredOrder).ToList();
    }
}
