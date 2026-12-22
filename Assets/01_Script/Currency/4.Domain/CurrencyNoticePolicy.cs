using System.Collections.Generic;
using System.Linq;

// 표시 중인 알림을 관리한다. 같은 종류는 새로 만들지 않고 표시 시간만 다시 센다.
public class CurrencyNoticePolicy
{
    private readonly Dictionary<CurrencyNoticeType, Entry> _entries = new Dictionary<CurrencyNoticeType, Entry>();

    // 종류 순서대로 돌려주므로 시간이 갱신돼도 위치가 바뀌지 않는다.
    public IReadOnlyList<CurrencyNotice> Notices =>
        _entries.OrderBy(pair => pair.Key).Select(pair => pair.Value.Notice).ToList();

    // 새로 만들었으면 true, 표시 시간만 갱신했으면 false다.
    public bool Show(CurrencyNotice notice, float duration)
    {
        bool isNew = !_entries.ContainsKey(notice.Type);
        // 같은 문구여도 마지막에 실제로 사라진 양을 보여 준다.
        _entries[notice.Type] = new Entry(notice, duration);
        return isNew;
    }

    // 시간이 지나 사라진 알림이 있으면 true다.
    public bool Tick(float deltaTime)
    {
        foreach (Entry entry in _entries.Values)
        {
            entry.Remaining -= deltaTime;
        }

        return Remove(_entries.Values.Where(entry => entry.Remaining <= 0));
    }

    // 부족이 해소되면 그 재화의 부족 알림을 지운다.
    public bool ClearShortage(CurrencyType currency)
    {
        return Remove(_entries.Values.Where(entry => entry.Notice.IsShortage && entry.Notice.Currency == currency));
    }

    private bool Remove(IEnumerable<Entry> targets)
    {
        List<Entry> removed = targets.ToList();
        removed.ForEach(entry => _entries.Remove(entry.Notice.Type));
        return removed.Count > 0;
    }

    private class Entry
    {
        public Entry(CurrencyNotice notice, float remaining)
        {
            Notice = notice;
            Remaining = remaining;
        }

        public CurrencyNotice Notice { get; }

        public float Remaining { get; set; }
    }
}
