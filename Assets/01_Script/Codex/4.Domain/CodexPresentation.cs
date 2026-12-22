public class CodexPresentation
{
    public string[] RegisteredIds { get; set; }
    public string[] Categories { get; set; }
    public bool Complete { get; set; }
    public float Seconds { get; set; }
    public CodexGrowthDto Growth { get; set; }
    public bool Blocking => Complete || Categories.Length > 0;
}
