using System;
using System.Collections.Generic;

public class CodexPage
{
    public const int Size = 12;
    public string Category { get; set; }
    public int Index { get; set; }
    public int Pages { get; set; }
    public bool AllBuffLevels { get; set; }
    public CodexCard[] Cards { get; set; }
    public Dictionary<string, int> Unread { get; set; }
    public CodexGrowthDto Growth { get; set; }
    public int Percent => (int)Math.Round(100m * Growth.Registered / Growth.Target, MidpointRounding.AwayFromZero);

    public int CategoryPercent(string category, CodexConfigDto config)
    {
        return (int)Math.Round(100m * Growth.Counts[category] / CategoryTarget(category, config), MidpointRounding.AwayFromZero);
    }

    public static int CategoryTarget(string category, CodexConfigDto config)
    {
        return category switch
        {
            "equipment" => config.EquipmentTarget,
            "relic" => config.RelicTarget,
            "synergy" => config.SynergyTarget,
            "buff" => config.BuffTarget,
            _ => throw new ArgumentException(nameof(category))
        };
    }
}
