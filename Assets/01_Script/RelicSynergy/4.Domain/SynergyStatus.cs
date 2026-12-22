public class SynergyStatus
{
    public string SynergyId { get; set; }
    public int OwnedCount { get; set; }
    public bool IsActive { get; set; }
    public string MissingRelicId { get; set; }
    public SynergyDiscoveryState Discovery { get; set; }
    public bool IsNew { get; set; }
    public string Hint { get; set; }
    public string EffectText { get; set; }
    public string Description { get; set; }
}
