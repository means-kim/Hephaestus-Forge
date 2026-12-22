using System;

public static class RelicEffectResolver
{
    public static int Round(decimal value)
    {
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    public static int? Period(RelicEffectDto effect, decimal multiplier)
    {
        if (effect.EffectType.StartsWith("growth_", StringComparison.Ordinal))
        {
            return effect.Interval;
        }

        return effect.Interval.HasValue ? Math.Max(1, Round(effect.Interval.Value / multiplier)) : (int?)null;
    }

    public static decimal Resolve(RelicEffectDto effect, int growth, int combo, decimal multiplier)
    {
        decimal scale = effect.IsAmplifiable ? multiplier : 1m;
        decimal value = effect.Value * scale;
        switch (effect.EffectType)
        {
            case "growth_on_fail":
            case "growth_on_break":
                return Math.Min(effect.Cap.Value * scale, value * (growth / effect.Interval.Value));
            case "combo_great_success":
                return Math.Min(effect.Cap.Value * scale, value * combo);
            case "combo_additional_level":
                return combo >= effect.Threshold ? Round(value) : 0;
            case "additional_level":
            case "extra_ether":
                return Round(value);
            case "break_replacement":
                return effect.Value;
            case "drop_protection_chance":
            case "sale_extra_chance":
                return Math.Min(effect.Cap ?? 1m, value);
            default:
                return value;
        }
    }
}
