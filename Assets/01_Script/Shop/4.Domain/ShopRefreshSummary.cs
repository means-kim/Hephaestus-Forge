public static class ShopRefreshSummary
{
    public static float Duration(ShopConfigDto config, ShopResponseDto result)
    {
        if (result.IsTripleLegendary && result.NewLegendaryCount == 3)
        {
            return config.TripleLegendaryDuration;
        }

        return result.NewLegendaryCount > 0 ? config.LegendaryRefreshDuration : config.RefreshDuration;
    }
}
