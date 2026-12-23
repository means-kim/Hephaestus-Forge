using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Cysharp.Threading.Tasks;

public class CodexManager
{
    // 전체 상태를 다시 받기 전에도 로그아웃과 회차 전환을 감지한다.
    public Func<(string SessionId, string RunId)> RequestContext { private get; set; }

    private readonly MasterDataManager _master;
    private readonly CodexRepository _repository;
    private readonly BuffManager _buffs;
    private readonly RequestStatusManager _status;
    private CodexProgress _progress = new CodexProgress();
    private (string SessionId, string RunId)? _owner;
    private readonly CodexEventHistory _history = new CodexEventHistory();
    private readonly HashSet<string> _knownArt = new();
    private readonly HashSet<string> _pendingArt = new();
    private UniTaskCompletionSource _completion;
    private CancellationTokenSource _presentationLifetime;
    private int _resumeVersion;
    private string _detailRun;
    private CodexEventDto[] _detailEvents;
    private UniTaskCompletionSource _detailWait;
    private CancellationTokenSource _detailLifetime;
    private readonly Func<IDisposable> _pausePlay;
    private IDisposable _buffPause;
    private IDisposable _playPause;
    private IDisposable _readingLock;
    private CodexStateDto _state;
    private readonly RelicManager _relics;
    private UniTaskCompletionSource _saving;
    private bool _flushAgain;

    public CodexManager(MasterDataManager master, CodexRepository repository, BuffManager buffs,
        RequestStatusManager status, Func<IDisposable> pausePlay, RelicManager relics = null)
    {
        _master = master;
        _repository = repository;
        _buffs = buffs;
        _status = status;
        _pausePlay = pausePlay;
        _relics = relics;
    }

    public event Action Changed;
    public event Action Resumed;
    public event Action<bool> OpenChanged;
    public event Action<bool> CompletionChanged;
    public bool Completing => _completion != null;
    public bool IsOpen => _buffPause != null;
    public bool ReadingSuspended => IsOpen && _readingLock == null;
    // 로그인 직후 도감이 없는 응답이 먼저 와도 지난 계정의 책갈피와 읽음은 노출하지 않는다.
    private bool SameAccount => RequestContext == null
        || (_owner?.SessionId != null && _owner?.SessionId == RequestContext().SessionId);
    private CodexStateDto CurrentBook => SameAccount ? _state : null;
    public bool CoverSeen => CurrentBook?.CoverSeen == true;
    public string LastCategory => CurrentBook?.LastCategory ?? "equipment";
    public int Unread => CurrentBook?.Entries.Count(e => e.IsNew) ?? 0;
    public bool TakeReveal(string id) => SameAccount && IsOpen && _pendingArt.Remove(id);
    public CodexGrowthDto Growth => CurrentBook?.Growth;
    public CodexConfigDto Config => _master.Rules.Get<CodexConfigDto>("codex", "codex_config");

    // 이어하기에서만 사용한다. 행동 응답은 Restore 이후 해당 행동 연출 순서에 맞춰 PlayAsync를 부른다.
    public void Resume(CodexStateDto snapshot)
    {
        ApplySnapshot(snapshot, true);
        _history.Resume(snapshot);
        _detailRun = null;
        _detailEvents = null;
        _resumeVersion++;
        // 이전 화면의 완료 콜백이 돌아오지 않아도 복원한 회차의 입력을 막지 않는다.
        _detailLifetime?.Cancel();
        _presentationLifetime?.Cancel();
        Resumed?.Invoke();
        Changed?.Invoke();
    }

    public CodexGrowthRow[] GrowthRows(int highest)
    {
        var currency = _master.Rules.Get<CurrencyConfigDto>(CurrencyConfigDto.SystemType, CurrencyConfigDto.ContentId);
        var table = _master.Rules.GetAll("shop", "shop_probability_table").Select(BalanceRuleSet.Read<ShopProbabilityDto>);
        var basis = ShopGradeWeightCalculator.Calculate(table, highest, new[] { "common", "rare", "legendary" });
        return CodexGrowthRow.Build(Growth, Config, Items("equipment").Sum(i => i.StartGold), currency, basis);
    }

    private bool CanPresent(string runId, bool afterDetail)
    {
        if (RequestContext == null)
        {
            return true;
        }
        var current = RequestContext();
        if (current.SessionId == null || current.SessionId != _owner?.SessionId)
        {
            return false;
        }
        if (runId == null || runId != _owner?.RunId)
        {
            return false;
        }
        // 초심 상세는 회차를 떠나 RunVersion이 비워진 뒤에도 같은 로그인에서 이어진다.
        return current.RunId == runId || (afterDetail && current.RunId == null);
    }

    public UniTask AfterEnhanceAsync(string runId, EnhanceResultDto result, Func<CodexPresentation, UniTask> show)
    {
        if (result?.CodexEvents == null || result.CodexEvents.Length == 0)
        {
            return UniTask.CompletedTask;
        }
        if (!CanPresent(runId, false))
        {
            return UniTask.CompletedTask;
        }
        if (!result.IsCleared)
        {
            return PlayAsync(result.CodexEvents, show);
        }
        if (string.IsNullOrEmpty(runId))
        {
            throw new ArgumentException("초심 상세 확인에는 회차 키가 필요합니다.", nameof(runId));
        }
        _detailRun = runId;
        _detailEvents = result.CodexEvents;
        return UniTask.CompletedTask;
    }

    public async UniTask AfterDetailAsync(string runId, Func<CodexPresentation, UniTask> show)
    {
        if (_detailEvents == null || _detailRun != runId)
        {
            return;
        }
        if (_detailWait != null)
        {
            await _detailWait.Task;
            return;
        }
        var events = _detailEvents;
        var finished = new UniTaskCompletionSource();
        using var lifetime = new CancellationTokenSource();
        _detailWait = finished;
        _detailLifetime = lifetime;
        try
        {
            if (CanPresent(runId, true))
            {
                await PlayAsync(events, show, lifetime.Token);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // 복원으로 종료된 이전 회차의 등록이다.
        }
        finally
        {
            _detailWait = null;
            _detailLifetime = null;
            if (_detailEvents == events)
            {
                _detailRun = null;
                _detailEvents = null;
            }
            finished.TrySetResult();
        }
    }

    // 구매 응답을 반영한 뒤에도 유물과 시너지 연출 사이에 로그아웃할 수 있다.
    public UniTask AfterPurchaseAsync(CodexEventDto[] events, Func<CodexPresentation, UniTask> show)
    {
        return CanPresent(_owner?.RunId, false) ? PlayAsync(events, show) : UniTask.CompletedTask;
    }

    public UniTask PlayAsync(CodexEventDto[] events, Func<CodexPresentation, UniTask> show)
    {
        return PlayAsync(events, show, CancellationToken.None);
    }

    private async UniTask PlayAsync(CodexEventDto[] events, Func<CodexPresentation, UniTask> show, CancellationToken detail)
    {
        int version = _resumeVersion;
        var context = RequestContext?.Invoke();
        while (_completion != null)
        {
            await _completion.Task;
            // 이어하기 전에 대기하던 연출은 새 회차의 이력과 잠금을 건드리지 않는다.
            if (version != _resumeVersion || context != RequestContext?.Invoke())
            {
                return;
            }
        }

        var presentation = _history.Take(events, Config, Growth);
        if (presentation == null)
        {
            return;
        }

        if (!presentation.Blocking)
        {
            // 초심 상세 뒤에는 입력·B02 잠금 없이 배지가 사라진 뒤 본편으로 넘긴다.
            if (detail.CanBeCanceled)
            {
                await show(presentation).AttachExternalCancellation(detail);
            }
            else
            {
                show(presentation).Forget();
            }
            return;
        }

        using var input = _status.LockInput();
        using var timer = _buffs.PauseTimer();
        using var play = _pausePlay?.Invoke();
        using var lifetime = new CancellationTokenSource();
        _presentationLifetime = lifetime;
        var finished = new UniTaskCompletionSource();
        _completion = finished;
        try
        {
            CompletionChanged?.Invoke(true);
            if (!lifetime.IsCancellationRequested)
            {
                await show(presentation).AttachExternalCancellation(lifetime.Token);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            // 복원에 의한 종료는 정상적인 화면 전환이다.
        }
        finally
        {
            _presentationLifetime = null;
            _completion = null;
            try
            {
                CompletionChanged?.Invoke(false);
            }
            finally
            {
                finished.TrySetResult();
            }
        }
    }

    public void Restore(CodexStateDto snapshot)
    {
        if (!SameAccount)
        {
            // 첫 전체 상태가 행동 응답에 실린 경우에도 이전 계정의 변경분을 합치지 않는다.
            if (RequestContext().SessionId != null)
            {
                Resume(snapshot);
            }
            return;
        }
        ApplySnapshot(snapshot);
        Changed?.Invoke();
    }

    internal static void ValidateSnapshot(CodexStateDto snapshot)
    {
        if (snapshot?.Entries == null || (snapshot.Growth?.Target ?? 0) <= 0)
        {
            throw new JsonException("도감 상태가 올바르지 않습니다.");
        }
        if (snapshot.Entries.Any(entry => entry == null))
        {
            throw new JsonException("도감 항목이 누락되었습니다.");
        }
    }

    private void ApplySnapshot(CodexStateDto snapshot, bool resume = false)
    {
        ValidateSnapshot(snapshot);
        if (resume)
        {
            var context = RequestContext?.Invoke();
            // 같은 로그인 안에서는 실패한 읽음 저장을 재시도하되 다른 세션으로 넘기지 않는다.
            if (_owner?.SessionId != context?.SessionId)
            {
                _progress = new CodexProgress();
            }
            // 같은 회차 복원 중에도 저장 순서를 유지해 이전 책갈피가 뒤늦게 덮어쓰지 않게 한다.
            if (_owner != context)
            {
                _owner = context;
                _saving = null;
                _flushAgain = false;
            }
            _progress.ResetConfirmed();
            _knownArt.Clear();
            _pendingArt.Clear();
        }
        // 상점에서 발견만 한 유물은 등록 전까지 실루엣을 유지한다.
        foreach (var entry in snapshot.Entries)
        {
            if (entry.Status != "registered" && entry.Category != "synergy")
            {
                continue;
            }
            if (_knownArt.Add(entry.ContentId) && !resume && _state != null)
            {
                _pendingArt.Add(entry.ContentId);
            }
        }
        _progress.Overlay(snapshot);
        _state = snapshot;
    }

    public bool Open()
    {
        if (IsOpen || CurrentBook == null)
        {
            return false;
        }

        if (_status.IsInputLocked || Completing)
        {
            return false;
        }

        _playPause = _pausePlay?.Invoke();
        _buffPause = _buffs.PauseTimer();
        _readingLock = _status.LockInput();
        try
        {
            OpenChanged?.Invoke(true);
            return IsOpen;
        }
        catch
        {
            Close();
            throw;
        }
    }

    // 탭 이탈 시 열람 잠금만 일시정지에 넘긴다. 책과 시간 정지, 완성 연출은 유지한다.
    public void SuspendReading(bool suspended)
    {
        if (!IsOpen || suspended == ReadingSuspended)
        {
            return;
        }
        _readingLock?.Dispose();
        _readingLock = suspended ? null : _status.LockInput();
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        var buff = _buffPause;
        var play = _playPause;
        var input = _readingLock;
        _buffPause = null;
        _playPause = null;
        _readingLock = null;
        try
        {
            using (input)
            using (buff)
            {
                play?.Dispose();
            }
        }
        finally
        {
            OpenChanged?.Invoke(false);
        }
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

    // 등록이 확정된 항목의 표시에만 쓴다. 이름이 없어도 내부 ID는 보여 주지 않는다.
    public string BadgeName(string id)
    {
        const string Unknown = "새 도감 항목";
        var item = _master.Rules.GetAll("codex", "codex_items").Select(BalanceRuleSet.Read<CodexItemDto>)
            .FirstOrDefault(i => i.ContentId == id);
        if (item == null || !Definitions(item.Category).TryGetValue(id, out var source))
        {
            return Unknown;
        }

        string name = source.TryGetProperty("name", out var value) ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(name) ? Unknown : name;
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
                .Select(i => Card(i, items, entries.GetValueOrDefault(i.ContentId), definitions[i.ContentId])).ToArray(),
            AllBuffLevels = _state.Entries.Count(e => e.Category == "buff" && e.HighestLevel == 5) == Config.BuffTarget,
            Unread = _state.Entries.Where(e => e.IsNew).GroupBy(e => e.Category).ToDictionary(g => g.Key, g => g.Count()),
            Growth = _state.Growth
        };
    }

    private CodexCard Card(CodexItemDto item, CodexItemDto[] items, CodexEntryDto entry, JsonElement source)
    {
        var card = CodexCard.Create(item, entry, source, items);
        if (entry == null)
        {
            return card;
        }

        if (item.Category == "buff" && card.Registered)
        {
            card.BuffLevels = _master.Rules.GetAll("buff", "buff_levels")
                .Where(r => r.RuleData.GetProperty("buff_id").GetString() == item.ContentId)
                .Select(BalanceRuleSet.Read<CodexBuffLevelDto>).OrderBy(l => l.Level)
                .Select(level => level.ForGrowth(Growth.BuffBonus)).ToArray();
        }

        if (card.Registered)
        {
            card.Reward = CodexRegistrationReward.Describe(item, items, Config);
        }

        card.SetLoadout(source, _relics?.GetEquippedIds());
        return card;
    }

    public CodexCard[] Related(string id)
    {
        var origin = _state.Entries.FirstOrDefault(e => e.ContentId == id);
        if (origin == null || !IsOpen)
        {
            return Array.Empty<CodexCard>();
        }

        bool fromRelic = origin.Category == "relic";
        if (!fromRelic && origin.Category != "synergy")
        {
            return Array.Empty<CodexCard>();
        }

        var rules = _master.Rules.GetAll("synergy", "synergies").Select(BalanceRuleSet.Read<SynergyDto>);
        var ids = fromRelic ? rules.Where(s => s.RequiredRelicIds.Contains(id)).Select(s => s.SynergyId)
            : rules.Single(s => s.SynergyId == id).RequiredRelicIds;
        string category = fromRelic ? "synergy" : "relic";
        var targets = Definitions(category);
        var items = Items(category).ToArray();
        return items.Where(i => ids.Contains(i.ContentId))
            .Select(i => Card(i, items, _state.Entries.FirstOrDefault(e => e.ContentId == i.ContentId), targets[i.ContentId])).ToArray();
    }

    public CodexPage Follow(string origin, string target)
    {
        var card = Related(origin).Single(c => c.ContentId == target);
        int index = Items(card.Category).TakeWhile(i => i.ContentId != target).Count();
        return Page(card.Category, index / CodexPage.Size);
    }

    public async UniTask<bool> SaveBeforeLeavingAsync()
    {
        if (!SameAccount || !_progress.HasChanges)
        {
            return true;
        }
        var owner = _owner;
        try
        {
            await FlushAsync();
        }
        catch (TimeoutException)
        {
            return false;
        }
        return owner == _owner && owner == RequestContext?.Invoke() && !_progress.HasChanges;
    }

    public UniTask FlushAsync()
    {
        if (_owner != RequestContext?.Invoke())
        {
            return UniTask.CompletedTask;
        }
        if (_saving != null)
        {
            _flushAgain = true;
            return _saving.Task;
        }

        if (!_progress.HasChanges)
        {
            return UniTask.CompletedTask;
        }

        var completion = new UniTaskCompletionSource();
        _saving = completion;
        SaveAsync(completion).Forget();
        return completion.Task;
    }

    // 주기 저장 중 타이틀 이동이나 탭 이탈이 겹치면 마지막 변경분까지 보낸 뒤 반환한다.
    private async UniTask SaveAsync(UniTaskCompletionSource completion)
    {
        try
        {
            do
            {
                _flushAgain = false;
                var changes = _progress.Capture();
                bool saved;
                try
                {
                    saved = await _repository.SaveAsync(changes);
                }
                catch (TimeoutException) when (_saving == completion && _flushAgain)
                {
                    // 대기 중인 이탈 저장에 미확인 읽음도 포함한다. 단독 요청은 예외를 전달한다.
                    saved = false;
                }
                if (_saving != completion || _owner != RequestContext?.Invoke())
                {
                    break;
                }
                if (saved)
                {
                    _progress.Confirm(changes);
                }
            }
            while (_flushAgain && _progress.HasChanges);
        }
        catch (Exception error)
        {
            if (_saving == completion)
            {
                _saving = null;
            }
            completion.TrySetException(error);
            return;
        }

        if (_saving == completion)
        {
            _saving = null;
        }
        completion.TrySetResult();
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
