using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;

public class ShopManager
{
    // 전체 상태를 다시 받기 전에도 로그아웃과 회차 전환을 감지한다.
    public Func<(string SessionId, string RunId)> RequestContext { private get; set; }
    public Func<long?> CurrentSaveVersion { private get; set; }
    private bool _approvalCancelled;

    private readonly ShopRepository _repository;
    private readonly MasterDataManager _master;
    private readonly RequestStatusManager _status;
    private readonly CurrencyManager _currency;
    private readonly RelicManager _relics;
    private readonly SynergyManager _synergy;
    private readonly BuffManager _buffs;
    private readonly CodexManager _codex;
    private IDisposable _pause;
    private long? _seenVersion;
    private (int Count, int Consumed) _usage;

    public ShopManager(ShopRepository repository, MasterDataManager master, RequestStatusManager status,
        CurrencyManager currency, RelicManager relics, SynergyManager synergy, BuffManager buffs, CodexManager codex = null)
    {
        _repository = repository;
        _master = master;
        _status = status;
        _currency = currency;
        _relics = relics;
        _synergy = synergy;
        _buffs = buffs;
        _codex = codex;
        if (_currency != null && _relics != null)
        {
            _currency.Changed += CheckRefund;
        }
    }

    public event Action Changed;
    internal event Action RefundChanged;

    public event Action<ShopState> StateChanged;
    public ShopState State { get; private set; }
    public ShopStateDto Snapshot { get; private set; }
    internal int CurrentEther => _currency.Balance.Ether;

    // 서버에 아직 저장하지 못한 확인. 주기 저장이 가져간다.
    public ShopSeenDto UnsavedSeen { get; private set; }
    public ShopConfigDto Config => _master.Rules.Get<ShopConfigDto>("shop", "shop_config");
    public bool Busy => State == ShopState.Requesting || State == ShopState.Animating;
    public bool CanInteract => !_status.IsInputLocked && State == ShopState.Idle;

    public void CancelApproval() => _approvalCancelled = true;

    // 강화 응답은 유물 뒤에 재화를 적용한다. 상품을 다시 뽑지 않아도 교체 가능 여부는 바뀐다.
    private void CheckRefund()
    {
        var previous = _usage;
        _usage = _relics.GetUsage();
        if (Snapshot == null || State != ShopState.Closed)
        {
            return;
        }
        if (_usage.Count < previous.Count || _usage.Consumed > previous.Consumed)
        {
            RefundChanged?.Invoke();
        }
    }

    public async UniTask<bool> ApproveAsync(long version, Func<UniTask<bool?>> check, Func<UniTask<bool>> confirm)
    {
        if (!CanInteract || Snapshot.ShopVersion != version)
        {
            return false;
        }

        var original = Snapshot;
        var context = RequestContext?.Invoke();
        _approvalCancelled = false;
        long? checkedVersion;
        bool IsCurrent()
        {
            if (_approvalCancelled || _pause == null)
            {
                return false;
            }
            if (Snapshot != original || original.ShopVersion != version)
            {
                return false;
            }
            return context == RequestContext?.Invoke();
        }

        try
        {
            // 회생 검사는 공용 잠금 중에 생략되므로 중복 클릭은 상점 상태로 먼저 막는다.
            SetState(ShopState.Requesting);
            bool? warning = await check();
            if (!warning.HasValue || _status.IsInputLocked)
            {
                return false;
            }
            if (!IsCurrent())
            {
                return false;
            }

            // 회생 검사 응답도 저장 버전을 갱신하므로 검사 직후를 기준으로 삼는다.
            checkedVersion = CurrentSaveVersion?.Invoke();
            if (CurrentSaveVersion != null && !checkedVersion.HasValue)
            {
                return false;
            }

            if (warning.Value)
            {
                using var input = _status.LockInput();
                if (!await confirm())
                {
                    return false;
                }
            }
        }
        finally
        {
            SetState(_pause == null ? ShopState.Closed : ShopState.Idle);
        }

        bool ready = CanInteract && IsCurrent();
        return ready && checkedVersion == CurrentSaveVersion?.Invoke();
    }

    // 화면 파괴는 일반 닫기와 달리 요청 중에도 상점 소유 토큰을 회수해야 한다.
    public void DetachView()
    {
        _pause?.Dispose();
        _pause = null;
        if (State == ShopState.Idle)
        {
            SetState(ShopState.Closed);
        }
    }

    public bool SetOpen(bool open)
    {
        if (Busy || _status.IsInputLocked)
        {
            return false;
        }

        if (Snapshot == null || open == (State == ShopState.Idle))
        {
            return false;
        }

        _pause?.Dispose();
        _pause = open ? _buffs.PauseTimer() : null;
        SetState(open ? ShopState.Idle : ShopState.Closed);
        return true;
    }

    // 이어하기와 판매 자동 갱신은 화면을 열거나 구매 연출을 재생하지 않는다.
    public void Restore(ShopStateDto snapshot)
    {
        Validate(snapshot);
        ApplyShop(snapshot);
    }

    // 화면에 표시한 상품의 NEW만 끈다. 그 사이 상품이 바뀌었으면 새 상품의 NEW를 남긴다.
    public void MarkSeen(long version)
    {
        if (Snapshot?.HasNew != true || Snapshot.ShopVersion != version)
        {
            return;
        }

        Snapshot.HasNew = false;
        _seenVersion = version;
        UnsavedSeen = new ShopSeenDto { SeenVersion = version };
    }

    // 보내는 동안 새로 확인한 상품은 남긴다.
    public void ConfirmSeen(ShopSeenDto sent)
    {
        if (UnsavedSeen == sent)
        {
            UnsavedSeen = null;
        }
    }

    // 상품 버전은 회차마다 다시 시작하므로 다른 회차에 남기지 않는다.
    public void ForgetSeen()
    {
        _seenVersion = null;
        UnsavedSeen = null;
    }

    private void Validate(ShopStateDto snapshot)
    {
        var slots = snapshot?.Slots;
        if (slots == null || slots.Length != Config.SlotCount)
        {
            throw new JsonException("상품 수가 올바르지 않습니다.");
        }

        if (slots.Any(s => string.IsNullOrWhiteSpace(s?.RelicId)))
        {
            throw new JsonException("상품에 유물 정보가 없습니다.");
        }

        if (slots.Where((s, i) => s.SlotIndex != i).Any() || slots.Select(s => s.RelicId).Distinct().Count() != slots.Length)
        {
            throw new JsonException("상품 번호나 유물이 중복됩니다.");
        }

        bool invalid = slots.Any(s => s.IsLocked && s.IsPurchased);
        if (slots.Count(s => s.IsLocked) > Config.MaxLockedCount || invalid)
        {
            throw new JsonException("잠금 상태가 올바르지 않습니다.");
        }
    }

    private void ApplyShop(ShopStateDto snapshot)
    {
        // 확인을 저장하기 전에 만들어진 응답은 이미 본 상품을 NEW로 돌려준다.
        if (snapshot.ShopVersion == _seenVersion)
        {
            snapshot.HasNew = false;
        }

        Snapshot = snapshot;
        _usage = _relics?.GetUsage() ?? default;
        Changed?.Invoke();
    }

    public ShopViewData View(int highest, int combo, decimal rareBonus, decimal legendaryBonus)
    {
        var catalog = _master.Rules.GetAll("relic", "relics").Select(BalanceRuleSet.Read<RelicDto>).ToDictionary(r => r.RelicId);
        var owned = _relics.GetEquippedIds();
        var excluded = owned.Concat(Snapshot.Slots.Where(s => s.IsLocked).Select(s => s.RelicId));
        var grades = catalog.Keys.Except(excluded).Select(id => catalog[id].Grade);
        var table = _master.Rules.GetAll("shop", "shop_probability_table").Select(BalanceRuleSet.Read<ShopProbabilityDto>);
        if (_codex?.Growth != null)
        {
            rareBonus = _codex.Growth.RareBonus;
            legendaryBonus = _codex.Growth.LegendaryBonus;
        }
        var slots = _relics.GetSlots();
        int ether = _currency.Balance.Ether;
        return new ShopViewData
        {
            Version = Snapshot.ShopVersion,
            Cards = Snapshot.Slots.Select(s => Card(s, catalog, slots, owned.Contains(s.RelicId), ether, combo)).ToArray(),
            Probability = ShopGradeWeightCalculator.Calculate(table, highest, grades, rareBonus, legendaryBonus),
            Free = Snapshot.FreeRefreshRemaining,
            Cost = Snapshot.FreeRefreshRemaining > 0 ? 0 : Config.RefreshCost,
            Ether = ether,
            HasNew = Snapshot.HasNew
        };
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> RefreshAsync(long version, Func<ShopResponseDto, UniTask> play)
    {
        bool free = Snapshot?.FreeRefreshRemaining > 0;
        UniTask PlayRefresh(ShopResponseDto result)
        {
            if (result != null)
            {
                var catalog = _master.Rules.GetAll("relic", "relics").Select(BalanceRuleSet.Read<RelicDto>);
                ShopRefreshSummary.CountFresh(result, Snapshot.Slots, catalog);
                result.FreeRefresh = free;
            }

            return play(result);
        }

        return RunAsync(version, () => _repository.RefreshAsync(version), play == null ? null : PlayRefresh, refresh: true);
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> ToggleAsync(long version, ShopSlotDto slot, Func<ShopResponseDto, UniTask> play)
    {
        if (!IsOffered(slot, checkLock: true))
        {
            return UniTask.FromResult<RpcResponseDto<ShopResponseDto>>(null);
        }

        return RunAsync(version, () => _repository.ToggleAsync(version, slot), play, toggleIndex: slot.SlotIndex);
    }

    private bool IsOffered(ShopSlotDto slot, bool checkLock = false)
    {
        if (Snapshot == null || slot == null)
        {
            return false;
        }

        var current = Snapshot.Slots.FirstOrDefault(s => s.SlotIndex == slot.SlotIndex);
        if (current == null || current.IsPurchased)
        {
            return false;
        }

        // 잠금만 바뀌면 상품 버전은 그대로다. 이전 카드의 입력으로 잠금을 다시 뒤집지 않는다.
        if (checkLock && current.IsLocked != slot.IsLocked)
        {
            return false;
        }

        return current.RelicId == slot.RelicId;
    }

    public UniTask<RpcResponseDto<ShopResponseDto>> PurchaseAsync(long version, ShopSlotDto slot, ShopReplacement replace,
        Func<ShopResponseDto, UniTask> play)
    {
        if (!IsOffered(slot))
        {
            return UniTask.FromResult<RpcResponseDto<ShopResponseDto>>(null);
        }

        if (replace != null && CanInteract)
        {
            // 인접 증폭까지 달라질 수 있으므로 선택한 칸 외의 이동도 다시 확인한다.
            var current = _relics.GetSlots().Summary(0).Slots;
            bool matches = replace.Matches(current, _currency.Balance.Ether, slot.RelicId);
            if (!matches || replace.Missing > 0)
            {
                Changed?.Invoke();
                return UniTask.FromResult(new RpcResponseDto<ShopResponseDto>
                {
                    ErrorCode = matches ? RpcErrorCode.InsufficientEther : RpcErrorCode.InvalidRelic,
                    Message = matches ? $"교체 후에도 에테르가 {replace.Missing} 부족합니다."
                        : "상품이나 유물 상태, 에테르 잔액이 변경되었습니다. 교체 대상을 다시 선택하세요."
                });
            }
        }

        int? target = replace?.Move.Removed.SlotIndex;
        return RunAsync(version, () => _repository.PurchaseAsync(version, slot, target), play);
    }

    private ShopCard Card(ShopSlotDto slot, IReadOnlyDictionary<string, RelicDto> catalog, RelicSlots slots,
        bool owned, int ether, int combo)
    {
        var relic = catalog[slot.RelicId];
        var card = new ShopCard { Slot = slot, Relic = relic };
        bool space = slots.FirstEmpty.HasValue;
        bool needsSwap = !space || ether < relic.Price;
        bool eligible = !owned && !slot.IsPurchased;
        if (needsSwap && eligible)
        {
            int limit = _currency.Config.MaxEther;
            card.Choices = slots.Summary(combo).Slots.Select(s =>
                new ShopReplacement(slots.Replace(s.SlotIndex, relic, combo), ether, relic.Price, limit, catalog)).ToArray();
        }

        card.Evaluate(owned, space, ether);
        return card;
    }

    private static void ValidateToggle(ShopStateDto original, ShopStateDto snapshot, int index)
    {
        // 잠금 이동은 상품을 다시 뽑지 않고 이전 잠금만 해제한다.
        if (snapshot.ShopVersion != original.ShopVersion)
        {
            throw new JsonException("잠금 응답에서 상품 버전이 변경되었습니다.");
        }
        foreach (var slot in original.Slots)
        {
            var next = snapshot.Slots[slot.SlotIndex];
            bool locked = slot.SlotIndex == index && !slot.IsLocked;
            bool changed = next.RelicId != slot.RelicId || next.IsPurchased != slot.IsPurchased;
            if (changed || next.IsLocked != locked)
            {
                throw new JsonException("잠금 응답의 상품이나 잠금 위치가 올바르지 않습니다.");
            }
        }
    }

    private async UniTask<RpcResponseDto<ShopResponseDto>> RunAsync(long version,
        Func<UniTask<RpcResponseDto<ShopResponseDto>>> send, Func<ShopResponseDto, UniTask> play,
        bool refresh = false, int? toggleIndex = null)
    {
        if (!CanInteract || version != Snapshot.ShopVersion)
        {
            return null;
        }

        try
        {
            // 요청 시작부터 상태 알림과 연출이 끝날 때까지 유물 이동도 차단한다.
            var original = Snapshot;
            var context = RequestContext?.Invoke();
            using var input = _status.LockInput();
            SetState(ShopState.Requesting);
            var response = await send();
            if (context != RequestContext?.Invoke())
            {
                return null;
            }
            if (response?.Success != true)
            {
                return response;
            }

            // 거절 후 재조회는 오류를 전달하고, 복원 전의 성공 응답만 버린다.
            if (Snapshot != original)
            {
                return null;
            }

            var changes = response.StateChanges;
            var snapshot = changes.GetProperty("shop").Deserialize<ShopStateDto>();
            Validate(snapshot);
            if (toggleIndex.HasValue)
            {
                ValidateToggle(original, snapshot, toggleIndex.Value);
            }
            // 구매와 잠금 전환은 잠금을 해제할 수 있지만 갱신은 같은 칸의 상품을 유지한다.
            if (refresh)
            {
                foreach (var locked in original.Slots.Where(slot => slot.IsLocked))
                {
                    var next = snapshot.Slots[locked.SlotIndex];
                    if (!next.IsLocked || next.RelicId != locked.RelicId)
                    {
                        throw new JsonException("갱신 응답에서 잠근 상품이 변경되었습니다.");
                    }
                }
            }
            // 도감이나 시너지 복원 실패로 잠긴 상품은 남고 구매 대금만 차감되는 일을 막는다.
            CodexStateDto codex = null;
            if (_codex != null && changes.TryGetProperty("codex", out var book))
            {
                codex = book.Deserialize<CodexStateDto>();
                CodexManager.ValidateSnapshot(codex);
            }
            if (changes.TryGetProperty("relics", out _))
            {
                var records = changes.GetProperty("synergy_records").Deserialize<SynergyRecordDto[]>();
                var pending = changes.GetProperty("synergy").GetProperty("pending").Deserialize<PendingEffectDto[]>();
                if (records == null || pending == null)
                {
                    throw new JsonException("구매 응답의 시너지 상태가 누락되었습니다.");
                }
                if (records.Any(record => record == null) || pending.Any(effect => effect == null))
                {
                    throw new JsonException("구매 응답의 시너지 항목이 누락되었습니다.");
                }
                _relics.Apply(changes.Deserialize<RelicChangesDto>());
                _synergy.Restore(records, pending);
            }

            _currency.ApplyStateChanges(changes);
            if (changes.TryGetProperty("enhance", out var enhance))
            {
                var preview = enhance.GetProperty("preview");
                if (preview.ValueKind == JsonValueKind.Object)
                {
                    _currency.SetEnhanceCost(preview.GetProperty("cost").GetInt64(), preview.GetProperty("is_free").GetBoolean());
                }
            }

            _buffs.ApplyStateChanges(changes);
            if (codex != null)
            {
                _codex.Restore(codex);
            }

            ApplyShop(snapshot);
            if (play != null && _pause != null)
            {
                SetState(ShopState.Animating);
                await play(response.Result);
            }

            return response;
        }
        finally
        {
            SetState(_pause == null ? ShopState.Closed : ShopState.Idle);
        }
    }

    private void SetState(ShopState state)
    {
        State = state;
        StateChanged?.Invoke(state);
    }
}
