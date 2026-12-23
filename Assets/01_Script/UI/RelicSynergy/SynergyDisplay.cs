using System;
using System.Collections.Generic;
using System.Linq;

public static class SynergyDisplay
{
    public static string Details(SynergyStatus status, SynergyDto rule, ISet<string> owned,
        Func<string, string> relicName, string hint)
    {
        if (status.Discovery == SynergyDiscoveryState.Undiscovered)
        {
            return $"필요 유물 {rule.RequiredRelicIds.Length}개\n{hint}";
        }

        string state = status.IsActive ? "활성화" : "비활성화";
        string progress = $"{state}   {status.OwnedCount} / {rule.RequiredRelicIds.Length}";
        if (status.Discovery == SynergyDiscoveryState.Revealed)
        {
            return $"{progress}\n{status.Hint ?? hint}\n{status.EffectText}".TrimEnd();
        }

        var relics = rule.RequiredRelicIds.Select(id => owned.Contains(id) ? relicName(id) : $"{relicName(id)} (미보유)");
        return $"{progress}\n{string.Join(" · ", relics)}\n{status.EffectText}";
    }

    public static decimal Duration(SynergyChangeDto change, SynergyConfigDto config)
    {
        return change.Activated.Select(item => item.Tier switch
        {
            "first_completion" => config.FirstCompletionDuration,
            "completed_before" => config.CompletedBeforeDuration,
            "reactivated_this_run" => config.ReactivationDuration,
            _ => 0m
        }).DefaultIfEmpty().Max();
    }

    public static string[] AccentIds(SynergyChangeDto change)
    {
        return change.Activated.Select(item => item.SynergyId).Distinct().ToArray();
    }

    public static string[] CelebrationIds(SynergyChangeDto change, SynergyStatus[] snapshot)
    {
        if (change.Activated.Length == 0)
        {
            return Array.Empty<string>();
        }

        // 두 번째 시너지만 새로 활성화되어도 기존 아이콘까지 함께 표시한다.
        return change.IsDual
            ? snapshot.Where(s => s.IsActive).Select(s => s.SynergyId).Distinct().ToArray()
            : AccentIds(change);
    }
}
