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
    private IDisposable _pause;
    private bool _skipped;
    private int _revision;
    private int _saved;

    public TutorialManager(BuffManager buffs)
    {
        _buffs = buffs;
    }

    public event Action<string[], bool> Loaded;
    public event Action<string[]> Queued;
    public event Action FirstSucceeded;
    public bool Ready { get; private set; }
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
            // 응답 유실 뒤 저장된 대기열과 단계 안내를 합쳐 T 번호순으로 한 번만 공개한다.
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
        void Add(string id, bool condition)
        {
            if (!condition || _completed.Contains(id))
            {
                return;
            }
            if (_pending.Add(id))
            {
                added.Add(id);
            }
        }

        Add("T02", level >= 5);
        Add("T03", triggers.HasFlag(TutorialTrigger.Growth));
        Add("T04", level >= 15);
        Add("T05", level >= 15);
        Add("T06", triggers.HasFlag(TutorialTrigger.Storage));
        Add("T07", triggers.HasFlag(TutorialTrigger.Ether));
        Add("T08", triggers.HasFlag(TutorialTrigger.Purchase));
        Add("T09", triggers.HasFlag(TutorialTrigger.Discovery));
        Add("T10", triggers.HasFlag(TutorialTrigger.Activation));
        Add("T11", triggers.HasFlag(TutorialTrigger.Destruction));
        Add("T12", triggers.HasFlag(TutorialTrigger.DestructionBuff));
        Add("T13", triggers.HasFlag(TutorialTrigger.Codex));
        Add("T14", finalReady);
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
