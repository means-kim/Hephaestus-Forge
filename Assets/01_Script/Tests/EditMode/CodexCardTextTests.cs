using System.Text.Json;
using NUnit.Framework;

public class CodexCardTextTests
{
    // 이름과 등급을 따로 그려도 문구가 겹치거나 빠지지 않아야 한다.
    [TestCase("equipment", null, "E20 ???", "강화 +95", "획득 힌트 · 힌트")]
    [TestCase("equipment", "registered", "이름", "신화 · +95 · 시작 골드 +0", "획득 힌트 · 힌트")]
    [TestCase("relic", null, "R17 ???", "", "획득 힌트 · 힌트")]
    [TestCase("relic", "discovered", "R17 이름", "신화 · 8 에테르", "효과\n획득 힌트 · 힌트")]
    [TestCase("relic", "registered", "이름", "신화 · 8 에테르", "효과\n획득 힌트 · 힌트")]
    [TestCase("buff", "registered", "이름", "", "획득 힌트 · 힌트")]
    public void DetailSplitsIntoHeadingStageAndBody(string category, string status, string heading, string stage, string body)
    {
        var item = new CodexItemDto
        {
            Category = category,
            RequiredLevel = category == "equipment" ? 95 : null,
            DisplayId = category == "equipment" ? "E20" : "R17",
            Hint = "힌트"
        };
        var entry = status == null ? null : new CodexEntryDto { Status = status };
        var source = JsonSerializer.SerializeToElement(new { name = "이름", grade = "mythic", price = 8, effect_text = "효과" });
        var card = CodexCard.Create(item, entry, source);
        Assert.AreEqual(heading, card.Heading);
        Assert.AreEqual(stage, card.StageText());
        Assert.AreEqual(body, card.BodyText());
    }
}
