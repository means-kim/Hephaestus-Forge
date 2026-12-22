using System;
using System.Text.Json;

public class CodexCard
{
    public string ContentId { get; private set; }
    public string Number { get; private set; }
    public string Name { get; private set; }
    public string Detail { get; private set; }
    public string Description { get; private set; }
    public string AssetKey { get; private set; }
    public bool IsNew { get; private set; }
    public bool Registered { get; private set; }
    public int[] Levels { get; private set; } = Array.Empty<int>();
    public int? Highest { get; private set; }

    // 미발견 카드에는 원본 기획 JSON을 노출하지 않는다.
    public static CodexCard Create(CodexItemDto item, CodexEntryDto entry, JsonElement source)
    {
        var card = new CodexCard
        {
            ContentId = item.ContentId,
            Number = item.DisplayId,
            Name = "???",
            Detail = item.Hint,
            IsNew = entry?.IsNew == true,
            Registered = entry?.Status == "registered"
        };
        if (entry == null)
        {
            return card;
        }

        if (!card.Registered && item.Category == "synergy")
        {
            card.Detail = Text(source, "discovery_hint") ?? item.Hint;
            return card;
        }

        card.Name = Text(source, "name");
        if (item.Category == "relic")
        {
            card.Detail = $"{Text(source, "grade")} · {source.GetProperty("price").GetInt32()} 에테르\n{Text(source, "effect_text")}";
        }

        if (!card.Registered)
        {
            return card;
        }

        card.AssetKey = Text(source, "asset_key");
        card.Description = Text(source, "lore") ?? Text(source, "description");
        card.Levels = entry.AcquiredLevels ?? Array.Empty<int>();
        card.Highest = entry.HighestLevel;
        if (item.Category == "equipment")
        {
            card.Detail = $"+{item.RequiredLevel} · 시작 골드 +{item.StartGold}";
        }
        else if (item.Category == "synergy")
        {
            card.Detail = Text(source, "effect_text");
        }

        return card;
    }

    private static string Text(JsonElement source, string key)
    {
        return source.TryGetProperty(key, out var value) ? value.GetString() : null;
    }
}
