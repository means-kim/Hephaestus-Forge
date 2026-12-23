public class SynergyPreview
{
    public string[] Activated { get; set; }
    public string[] Maintained { get; set; }
    public string[] Deactivated { get; set; }

    public string Describe()
    {
        static string List(string[] ids) => ids.Length > 0 ? string.Join(", ", ids) : "없음";
        return $"완성 {List(Activated)} / 유지 {List(Maintained)} / 해제 {List(Deactivated)}";
    }
}
