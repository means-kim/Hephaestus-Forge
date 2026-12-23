using System;
using System.Collections.Generic;

// 발생 조건과 저장은 외부에서 처리한다. 이력 수신 전 들어온 안내도 보관한다.
public class TutorialDisplayQueue
{
    private readonly SortedSet<string> _pending = new(StringComparer.Ordinal);
    private readonly HashSet<string> _seen = new();
    private bool _loaded;
    private bool _skipped;
    private string _active;

    public bool HistoryLoaded => _loaded;
    public string Current => _loaded ? _active : null;
    public bool Mandatory => Current == "T01";
    public bool CanSkip => _loaded && !Blocked;

    private bool Blocked => _skipped || Mandatory;

    public void Load(IEnumerable<string> completed, bool skipped)
    {
        _seen.Clear();
        _seen.UnionWith(completed);
        _skipped = skipped;
        _loaded = true;
        _pending.ExceptWith(_seen);
        // 같은 회차의 재동기화로 진행 중인 안내를 다음 안내 뒤로 보내지 않는다.
        if (!_seen.Contains("T01"))
        {
            _active = "T01";
        }
        else if (_skipped || _seen.Contains(_active))
        {
            _active = null;
        }
        Advance();
    }

    public void Enqueue(IEnumerable<string> ids)
    {
        foreach (string id in ids)
        {
            if (id == "T01" || TutorialCopy.Get(id).Line == null)
            {
                continue;
            }
            if (!_seen.Contains(id) && id != _active)
            {
                _pending.Add(id);
            }
        }
        Advance();
    }

    public string Close(bool firstSuccess)
    {
        if (Current == null || Mandatory != firstSuccess)
        {
            return null;
        }
        string id = Current;
        _seen.Add(id);
        _active = null;
        Advance();
        return id;
    }

    public bool Skip()
    {
        if (!CanSkip)
        {
            return false;
        }
        _skipped = true;
        _active = null;
        Advance();
        return true;
    }

    private void Advance()
    {
        if (_skipped)
        {
            _pending.Clear();
            return;
        }
        if (!_loaded || _active != null)
        {
            return;
        }
        if (_pending.Count > 0)
        {
            _active = _pending.Min;
            _pending.Remove(_active);
        }
    }
}
