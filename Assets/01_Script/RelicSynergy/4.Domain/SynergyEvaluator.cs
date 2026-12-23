using System;
using System.Collections.Generic;
using System.Linq;

public static class SynergyEvaluator
{
    public static SynergyStatus[] Evaluate(IEnumerable<SynergyDto> definitions, IEnumerable<string> equipped,
        IReadOnlyDictionary<string, SynergyRecordDto> records)
    {
        var owned = new HashSet<string>(equipped);
        return definitions.Select(rule =>
        {
            string[] missing = rule.RequiredRelicIds.Where(id => !owned.Contains(id)).ToArray();
            records.TryGetValue(rule.SynergyId, out var record);
            bool completed = record?.Status == "registered";
            return new SynergyStatus
            {
                SynergyId = rule.SynergyId,
                OwnedCount = rule.RequiredRelicIds.Length - missing.Length,
                IsActive = missing.Length == 0,
                MissingRelicId = missing.Length == 1 ? missing[0] : null,
                Discovery = completed ? SynergyDiscoveryState.Completed :
                    record == null ? SynergyDiscoveryState.Undiscovered : SynergyDiscoveryState.Revealed,
                IsNew = completed && record.IsNew,
                Hint = record != null ? rule.DiscoveryHint : null,
                EffectText = completed ? rule.EffectText : null,
                Description = completed ? rule.Description : null
            };
        }).ToArray();
    }

    public static string[] Active(IEnumerable<SynergyDto> definitions, ISet<string> owned)
    {
        return definitions.Where(rule => rule.RequiredRelicIds.All(owned.Contains))
            .Select(rule => rule.SynergyId).ToArray();
    }

    public static SynergyPreview Preview(SynergyDto[] definitions, IEnumerable<string> equipped,
        string incoming, string outgoing, int capacity)
    {
        var owned = new HashSet<string>(equipped);
        var before = Active(definitions, owned);
        if (string.IsNullOrEmpty(incoming) || owned.Contains(incoming))
        {
            throw new ArgumentException("구매할 유물을 확인하세요.", nameof(incoming));
        }

        if (outgoing != null && !owned.Remove(outgoing))
        {
            throw new ArgumentException("교체할 유물을 확인하세요.", nameof(outgoing));
        }

        if (owned.Count >= capacity)
        {
            throw new ArgumentException("교체할 유물이 필요합니다.", nameof(outgoing));
        }

        owned.Add(incoming);
        var after = Active(definitions, owned);
        return new SynergyPreview
        {
            Names = definitions.ToDictionary(rule => rule.SynergyId, rule => rule.Name),
            Activated = after.Except(before).ToArray(),
            Maintained = before.Intersect(after).ToArray(),
            Deactivated = before.Except(after).ToArray()
        };
    }

    public static Dictionary<string, string[]> Candidates(IEnumerable<SynergyStatus> statuses, IEnumerable<string> offers)
    {
        var available = new HashSet<string>(offers);
        return statuses.Where(s => s.MissingRelicId != null && available.Contains(s.MissingRelicId))
            .GroupBy(s => s.MissingRelicId)
            .ToDictionary(group => group.Key, group => group.Select(s => s.SynergyId).ToArray());
    }
}
