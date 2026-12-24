using System;
using System.Linq;
using System.Text.Json;

public class CodexCard
{
    public string ContentId { get; private set; }
    public string Category { get; private set; }
    public string Loadout { get; private set; }
    public CodexBuffLevelDto[] BuffLevels { get; internal set; } = Array.Empty<CodexBuffLevelDto>();
    public string Number { get; private set; }
    public string Name { get; private set; }
    public string Detail { get; private set; }
    public string Hint { get; private set; }
    public string Description { get; private set; }
    public string Quote { get; private set; }
    public string Reward { get; internal set; }
    public string AssetKey { get; private set; }
    public bool IsNew { get; private set; }
    public bool Registered { get; private set; }
    public bool Discovered { get; private set; }
    public bool ShowArtwork => Registered || (Discovered && Category == "synergy");
    public string Clue { get; private set; }
    public int[] Levels { get; private set; } = Array.Empty<int>();
    public int? Highest { get; private set; }

    // 미발견 카드에는 원본 기획 JSON을 노출하지 않는다.
    public static CodexCard Create(CodexItemDto item, CodexEntryDto entry, JsonElement source,
        CodexItemDto[] categoryItems = null)
    {
        var card = new CodexCard
        {
            ContentId = item.ContentId,
            Category = item.Category,
            Number = item.DisplayId,
            Name = "???",
            Hint = item.Hint,
            Discovered = entry?.Status == "discovered",
            Detail = item.Hint,
            IsNew = entry?.IsNew == true,
            Registered = entry?.Status == "registered"
        };
        // 장비는 발견 단계가 없다. 등록되지 않은 기록도 잠긴 카드로 취급한다.
        if (item.Category == "equipment" && !card.Registered)
        {
            card.Discovered = false;
            card.IsNew = false;
            card.Clue = item.RequiredLevel.HasValue ? $"강화 +{item.RequiredLevel}" : null;
            return card;
        }
        if (entry == null)
        {
            bool synergy = item.Category == "synergy" && source.ValueKind == JsonValueKind.Object;
            if (synergy && source.TryGetProperty("required_relic_ids", out var required))
            {
                card.Clue = $"필요 유물 {required.GetArrayLength()}개";
            }
            return card;
        }

        card.Name = Text(source, "name");
        if (!card.Registered && item.Category == "synergy")
        {
            card.AssetKey = Text(source, "asset_key");
            string hint = Text(source, "discovery_hint") ?? item.Hint;
            card.Detail = $"{hint}\n{SynergyHint(Text(source, "synergy_type"))}";
            return card;
        }

        if (item.Category == "relic")
        {
            card.Detail = $"{GradeName(Text(source, "grade"))} · {source.GetProperty("price").GetInt32()} 에테르\n{Text(source, "effect_text")}";
        }

        if (!card.Registered)
        {
            return card;
        }

        card.AssetKey = Text(source, "asset_key");
        card.Description = item.Description ?? Text(source, "lore") ?? Text(source, "description");
        card.Quote = item.Quote;
        card.Levels = entry.AcquiredLevels ?? Array.Empty<int>();
        card.Highest = entry.HighestLevel;
        if (item.Category == "equipment")
        {
            int? next = categoryItems?.Where(other => other.RequiredLevel > item.RequiredLevel)
                .Min(other => other.RequiredLevel);
            string range = next.HasValue ? $"+{item.RequiredLevel}~+{next.Value - 1}" : $"+{item.RequiredLevel}";
            card.Detail = $"{GradeName(Text(source, "grade"))} · {range} · 시작 골드 +{item.StartGold}";
        }
        else if (item.Category == "synergy")
        {
            card.Detail = Text(source, "effect_text");
        }
        else if (item.Category == "buff")
        {
            card.Detail = CodexBuffText.Describe(source) ?? item.Hint;
        }

        return card;
    }

    // 등록 전에는 기획상 공개된 정보와 획득 힌트만 합친다.
    public string PreviewText()
    {
        string heading = $"{Number} {Name} {Loadout}".TrimEnd();
        if (!string.IsNullOrEmpty(Clue))
        {
            heading += $"\n{Clue}";
        }
        if (Detail != Hint && !string.IsNullOrEmpty(Detail))
        {
            heading += $"\n{Detail}";
        }
        return Detail != null && Detail.StartsWith($"{Hint}\n", StringComparison.Ordinal)
            ? heading : $"{heading}\n획득 힌트 · {Hint}";
    }

    public string DetailText()
    {
        if (!Registered)
        {
            return Hint;
        }

        string text = $"{Name}  {Loadout}";
        if (Detail != Hint)
        {
            text += $"\n{Detail}";
        }

        if (!string.IsNullOrEmpty(Reward))
        {
            text += $"\n{Reward}";
        }

        if (!string.IsNullOrEmpty(Description))
        {
            text += $"\n{Description}";
        }

        if (!string.IsNullOrEmpty(Quote))
        {
            text += $"\n{Quote}\n— 헤파이스토스";
        }

        return $"{text}\n획득 힌트 · {Hint}";
    }

    // 상세 화면은 이름, 등급과 단계, 본문을 나눠 그린다. 공개 범위는 위 문구와 같다.
    public string Heading => Registered ? Name : $"{Number} {Name}";
    private string Grade => Category is "equipment" or "relic" && Detail != Hint ? Detail?.Split('\n')[0] : null;

    public string StageText()
    {
        return string.Join(" · ", new[] { Clue, Grade, Loadout }.Where(part => !string.IsNullOrEmpty(part)));
    }

    public string BodyText()
    {
        int heading = new[] { Heading, Clue, Grade }.Count(part => !string.IsNullOrEmpty(part));
        return string.Join("\n", (Registered ? DetailText() : PreviewText()).Split('\n').Skip(heading));
    }

    internal void SetLoadout(JsonElement source, string[] owned)
    {
        if (owned == null)
        {
            return;
        }

        if (Category == "relic")
        {
            Loadout = owned.Contains(ContentId) ? "장착 중" : "미장착";
        }
        else if (Category == "synergy")
        {
            string[] required = source.GetProperty("required_relic_ids").Deserialize<string[]>();
            int count = required.Count(owned.Contains);
            Loadout = $"구성 유물 {count}/{required.Length} · " + (count == required.Length ? "활성" : "비활성");
        }
    }

    private static string GradeName(string grade)
    {
        return grade switch
        {
            "common" => "일반",
            "uncommon" => "고급",
            "rare" => "희귀",
            "epic" => "영웅",
            "legendary" => "전설",
            "mythic" => "신화",
            "transcendent" => "초월",
            _ => "등급 미확인"
        };
    }

    private static string SynergyHint(string type)
    {
        return type switch
        {
            "Success" => "강화 성공 확률을 높입니다.",
            "GreatSuccess" => "대성공 확률을 높입니다.",
            "Protection" => "보호 횟수를 아낄 기회가 생깁니다.",
            "DropPrevention" => "미끄러짐과 대실패를 막습니다.",
            "Rebirth" => "파괴된 장비의 강화 단계를 일부 계승합니다.",
            "Combo" => "일반 실패 뒤에도 콤보를 일부 유지합니다.",
            _ => ""
        };
    }

    private static string Text(JsonElement source, string key)
    {
        return source.TryGetProperty(key, out var value) ? value.GetString() : null;
    }
}
