using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

public class TutorialManager
{
    private readonly SortedSet<string> _pending = new(StringComparer.Ordinal);
    private readonly HashSet<string> _completed = new();
    private readonly HashSet<string> _unsaved = new();
    private readonly BuffManager _buffs;
    private readonly MasterDataManager _master;
    private BalanceRuleSet _balance;
    private TutorialRuleSet _rules = TutorialRuleSet.Default;
    private IDisposable _pause;
    private bool _skipped;
    private int _revision;
    private int _saved;

    // 기획 데이터를 연결하지 않으면 기본 안내 규칙을 쓴다.
    public TutorialManager(BuffManager buffs, MasterDataManager master = null)
    {
        _buffs = buffs;
        _master = master;
    }

    public event Action<string[], bool> Loaded;
    public event Action<string[]> Queued;
    public event Action FirstSucceeded;

    // 회차에서 나왔다. 그 회차에서 시작한 연출의 결과는 더 받지 않는다.
    public event Action Left;
    public bool Ready { get; private set; }

    // 현재 회차의 밸런스 버전에 등록된 안내 규칙. 버전이 바뀔 때만 다시 읽는다.
    public TutorialRuleSet Rules
    {
        get
        {
            if (_balance != _master?.Rules)
            {
                _balance = _master.Rules;
                _rules = TutorialRuleSet.Read(_balance);
            }
            return _rules;
        }
    }

    public bool Mandatory => Ready && !_completed.Contains("T01");
    public bool AllowsOtherInput => Ready && !Mandatory;

    public void Restore(JsonElement state)
    {
        if (state.TryGetProperty("tutorial", out var history))
        {
            int highest = state.TryGetProperty("run", out var run) ? run.Deserialize<RunProgressDto>()?.HighestLevel ?? 0 : 0;
            int active = state.TryGetProperty("active_equipment", out var equipment)
                ? equipment.Deserialize<EquipmentInstanceDto>()?.CurrentLevel ?? 0 : 0;
            Load(history.Deserialize<TutorialHistoryDto>(), highest, active);
        }
    }

    public void Load(TutorialHistoryDto history) => Load(history, 0, 0);

    private void Load(TutorialHistoryDto history, int highest, int active)
    {
        _completed.UnionWith(history.Completed);
        if (history.FirstCompleted)
        {
            _completed.Add("T01");
        }
        _skipped |= history.Skipped;
        _pending.UnionWith(history.Pending);
        _pending.ExceptWith(_completed);
        if (_skipped)
        {
            _pending.Clear();
        }
        else if (highest > 0 || active > 0)
        {
            // 응답 유실 뒤 저장된 대기열과 단계 안내를 합쳐 한 번만 공개한다.
            Collect(TutorialTrigger.None, Math.Max(highest, active), active == 99);
        }

        Ready = true;
        if (Mandatory)
        {
            _pause ??= _buffs.PauseTimer();
        }
        else
        {
            Resume();
        }
        Loaded?.Invoke(_completed.ToArray(), _skipped);
        Queued?.Invoke(_pending.ToArray());
    }

    public void Leave()
    {
        Resume();
        Ready = false;
        _skipped = false;
        _completed.Clear();
        _pending.Clear();
        _unsaved.Clear();
        _saved = ++_revision;
        Left?.Invoke();
    }

    // 강화 RPC가 최초 성공을 확정한 경우에만 호출한다. 주기 저장에는 넣지 않는다.
    public void FirstConfirmed()
    {
        if (Mandatory)
        {
            _completed.Add("T01");
            Resume();
            FirstSucceeded?.Invoke();
        }
    }

    public void Observe(TutorialTrigger triggers, int level)
    {
        if (_skipped)
        {
            return;
        }

        var added = Collect(triggers, level, level == 99 && !triggers.HasFlag(TutorialTrigger.Destruction));
        if (Ready && added.Count > 0)
        {
            Queued?.Invoke(added.ToArray());
        }
    }

    private List<string> Collect(TutorialTrigger triggers, int level, bool finalReady)
    {
        var added = new List<string>();
        foreach (string id in Rules.Find(triggers, level, finalReady))
        {
            if (!_completed.Contains(id) && _pending.Add(id))
            {
                added.Add(id);
            }
        }
        if (added.Count > 0)
        {
            _revision++;
        }
        return added;
    }

    public void Complete(string id)
    {
        if (!AllowsOtherInput || id == "T01")
        {
            return;
        }
        if (_pending.Remove(id))
        {
            _completed.Add(id);
            _unsaved.Add(id);
            _revision++;
        }
    }

    public void Skip()
    {
        if (AllowsOtherInput && !_skipped)
        {
            _pending.Clear();
            _skipped = true;
            _revision++;
        }
    }

    public TutorialHistoryDto Changes(out int revision)
    {
        revision = _revision;
        if (!AllowsOtherInput || _saved == revision)
        {
            return null;
        }
        return new TutorialHistoryDto
        {
            Completed = _unsaved.OrderBy(id => id).ToArray(),
            Skipped = _skipped,
            Pending = _pending.ToArray()
        };
    }

    public void Saved(int revision)
    {
        if (revision == _revision)
        {
            _saved = revision;
            _unsaved.Clear();
        }
    }

    private void Resume()
    {
        _pause?.Dispose();
        _pause = null;
    }
}
