using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class CodexManager
{
    private readonly MasterDataManager _master;
    private readonly CodexRepository _repository;
    private readonly BuffManager _buffs;
    private readonly RequestStatusManager _status;
    private readonly CodexProgress _progress = new CodexProgress();
    private readonly Func<IDisposable> _pausePlay;
    private IDisposable _buffPause;
    private IDisposable _playPause;
    private CodexStateDto _state;
    private bool _saving;

    public CodexManager(MasterDataManager master, CodexRepository repository, BuffManager buffs,
        RequestStatusManager status, Func<IDisposable> pausePlay)
    {
        _master = master;
        _repository = repository;
        _buffs = buffs;
        _status = status;
        _pausePlay = pausePlay;
    }

    public event Action Changed;
    public event Action<bool> OpenChanged;
    public bool IsOpen => _buffPause != null;
    public bool CoverSeen => _state.CoverSeen;
    public string LastCategory => _state.LastCategory ?? "equipment";
    public int Unread => _state?.Entries.Count(e => e.IsNew) ?? 0;
    public CodexGrowthDto Growth => _state?.Growth;
    public CodexConfigDto Config => _master.Rules.Get<CodexConfigDto>("codex", "codex_config");

    public void Restore(CodexStateDto snapshot)
    {
        if (snapshot?.Entries == null || (snapshot.Growth?.Target ?? 0) <= 0)
        {
            throw new JsonException("도감 상태가 올바르지 않습니다.");
        }

        _progress.Overlay(snapshot);
        _state = snapshot;
        Changed?.Invoke();
    }

    public bool Open()
    {
        if (IsOpen || _state == null)
        {
            return false;
        }

        if (_status.IsInputLocked)
        {
            return false;
        }

        _playPause = _pausePlay?.Invoke();
        _buffPause = _buffs.PauseTimer();
        OpenChanged?.Invoke(true);
        return true;
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _buffPause.Dispose();
        _buffPause = null;
        _playPause?.Dispose();
        _playPause = null;
        OpenChanged?.Invoke(false);
    }

    public void MarkCover()
    {
        _progress.MarkCover(_state);
    }

    public void Display(string category)
    {
        if (!IsOpen || !Items(category).Any())
        {
            throw new InvalidOperationException("표시 중인 도감 카테고리를 확인하세요.");
        }

        _progress.Display(_state, category);
        Changed?.Invoke();
    }

    public CodexPage Page(string category, int page)
    {
        var items = Items(category).ToArray();
        int pages = (items.Length + CodexPage.Size - 1) / CodexPage.Size;
        int index = Math.Clamp(page, 0, pages - 1);
        var definitions = Definitions(category);
        var entries = _state.Entries.ToDictionary(e => e.ContentId);
        return new CodexPage
        {
            Category = category,
            Index = index,
            Pages = pages,
            Cards = items.Skip(index * CodexPage.Size).Take(CodexPage.Size)
                .Select(i => CodexCard.Create(i, entries.GetValueOrDefault(i.ContentId), definitions[i.ContentId])).ToArray(),
            Unread = _state.Entries.Where(e => e.IsNew).GroupBy(e => e.Category).ToDictionary(g => g.Key, g => g.Count()),
            Growth = _state.Growth
        };
    }

    public async UniTask FlushAsync()
    {
        if (_saving || !_progress.HasChanges)
        {
            return;
        }

        _saving = true;
        try
        {
            var changes = _progress.Capture();
            if (await _repository.SaveAsync(changes))
            {
                _progress.Confirm(changes);
            }
        }
        finally
        {
            _saving = false;
        }
    }

    private IEnumerable<CodexItemDto> Items(string category)
    {
        return _master.Rules.GetAll("codex", "codex_items").Select(BalanceRuleSet.Read<CodexItemDto>)
            .Where(i => i.Category == category).OrderBy(i => i.SortOrder);
    }

    private Dictionary<string, JsonElement> Definitions(string category)
    {
        string content = category switch
        {
            "equipment" => "equipment_definitions",
            "relic" => "relics",
            "synergy" => "synergies",
            "buff" => "buff_definitions",
            _ => throw new ArgumentException(nameof(category))
        };
        return _master.Rules.GetAll(category, content)
            .ToDictionary(r => r.RuleData.GetProperty(category + "_id").GetString(), r => r.RuleData);
    }
}
