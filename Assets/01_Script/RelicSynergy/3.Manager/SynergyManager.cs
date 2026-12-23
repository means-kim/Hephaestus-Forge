using System;
using System.Collections.Generic;
using System.Linq;

public class SynergyManager
{
    private readonly MasterDataManager _master;
    private readonly RelicManager _relics;
    private readonly Dictionary<string, SynergyRecordDto> _records = new Dictionary<string, SynergyRecordDto>();

    public SynergyManager(MasterDataManager master, RelicManager relics)
    {
        _master = master;
        _relics = relics;
    }

    public IReadOnlyList<PendingEffectDto> Pending { get; private set; } = Array.Empty<PendingEffectDto>();

    public SynergyConfigDto Config => _master.Rules.Get<SynergyConfigDto>("synergy", "synergy_config");

    public IEnumerable<SynergyEffectDto> Effects => _master.Rules.GetAll("synergy", "synergy_effects")
        .Select(BalanceRuleSet.Read<SynergyEffectDto>);

    // 이어하기는 서버의 전체 상태를 교체한다. 구매나 활성화 이벤트를 다시 만들지 않는다.
    public void Restore(IEnumerable<SynergyRecordDto> records, IEnumerable<PendingEffectDto> pending)
    {
        _records.Clear();
        foreach (var record in records.Where(r => r.Category == "synergy"))
        {
            _records[record.ContentId] = record;
        }

        ApplyPending(pending);
    }

    public void ApplyPending(IEnumerable<PendingEffectDto> pending)
    {
        Pending = pending.OrderBy(e => e.AcquiredOrder).ToArray();
    }

    public void ApplyPurchase(SynergyChangeDto change)
    {
        foreach (string id in change.Discovered)
        {
            _records.TryAdd(id, new SynergyRecordDto { Category = "synergy", ContentId = id, Status = "discovered" });
        }

        foreach (var item in change.Activated)
        {
            // 읽음까지 복원한 등록 기록은 이전 구매의 최초 완성 이벤트로 되돌리지 않는다.
            if (_records.TryGetValue(item.SynergyId, out var record) && record.Status == "registered")
            {
                continue;
            }
            if (item.Tier == "first_completion")
            {
                _records[item.SynergyId] = new SynergyRecordDto
                {
                    Category = "synergy",
                    ContentId = item.SynergyId,
                    Status = "registered",
                    IsNew = true
                };
            }
        }
    }

    public SynergyStatus[] GetStatus()
    {
        return SynergyEvaluator.Evaluate(Definitions(), _relics.GetEquippedIds(), _records);
    }

    public Dictionary<string, string[]> Candidates(IEnumerable<string> offers)
    {
        return SynergyEvaluator.Candidates(GetStatus(), offers);
    }

    public SynergyPreview Preview(string incoming, string outgoing)
    {
        int capacity = _master.Rules.Get<RelicConfigDto>("relic", "relic_config").SlotCount;
        return SynergyEvaluator.Preview(Definitions(), _relics.GetEquippedIds(), incoming, outgoing, capacity);
    }

    private SynergyDto[] Definitions()
    {
        return _master.Rules.GetAll("synergy", "synergies").Select(BalanceRuleSet.Read<SynergyDto>).ToArray();
    }
}
