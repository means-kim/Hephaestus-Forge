using System;

public class CodexGrowthRow
{
    public CodexGrowthRow(string label, decimal bonus, decimal maximum, decimal result, string unit, string timing)
    {
        Label = label;
        Bonus = bonus;
        Maximum = maximum;
        Result = result;
        Unit = unit;
        Timing = timing;
    }

    public string Label { get; }
    public decimal Bonus { get; }
    public decimal Maximum { get; }
    public decimal Result { get; }
    public string Unit { get; }
    public string Timing { get; }
    public decimal Ratio => Maximum > 0 ? Math.Clamp(Bonus / Maximum, 0m, 1m) : 0;
    public int Percent => (int)Math.Round(Ratio * 100, MidpointRounding.AwayFromZero);

    public static CodexGrowthRow[] Build(CodexGrowthDto growth, CodexConfigDto config, int equipmentGold,
        CurrencyConfigDto currency, ShopProbabilityDto basis)
    {
        int gold = equipmentGold + config.EquipmentGold + config.CompleteGold;
        int ether = config.SynergyTarget * config.SynergyEther + config.SynergyCompletionEther;
        int refresh = config.RelicRefresh + config.CompleteRefresh;
        decimal buff = config.BuffTarget * config.BuffBonus + config.BuffCompletionBonus;
        return new[]
        {
            new CodexGrowthRow("장비·전체 / 시작 골드", growth.GoldBonus, gold,
                Math.Min(currency.MaxGold, currency.InitialGold + growth.GoldBonus), "G", "다음 회차"),
            new CodexGrowthRow("시너지 / 시작 에테르", growth.EtherBonus, ether,
                Math.Min(currency.MaxEther, currency.InitialEther + growth.EtherBonus), "개", "다음 회차"),
            new CodexGrowthRow("유물 / 희귀", growth.RareBonus * 100, config.RareCap * 100,
                basis.RareWeight + growth.RareBonus * 100, "%p", "다음 추첨 · 후보 제외 전"),
            new CodexGrowthRow("유물 / 전설", growth.LegendaryBonus * 100, config.LegendaryCap * 100,
                basis.LegendaryWeight + growth.LegendaryBonus * 100, "%p", "다음 추첨 · 후보 제외 전"),
            new CodexGrowthRow("유물·전체 / 무료 갱신", growth.FreeRefreshMax, refresh,
                growth.FreeRefreshMax, "회", "이번 회차 지급 한도"),
            new CodexGrowthRow("버프 / 지속 효과", growth.BuffBonus * 100, buff * 100,
                100 + growth.BuffBonus * 100, "%", "새로 지급할 때")
        };
    }
}
