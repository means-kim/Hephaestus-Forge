using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 밸런스 버전 하나의 기획 데이터. 만든 뒤에는 바뀌지 않는다.
public class BalanceRuleSet
{
    private readonly ILookup<(string SystemType, string ContentId), BalanceRuleDto> _rules;

    public BalanceRuleSet(string versionId, IEnumerable<BalanceRuleDto> rules)
    {
        VersionId = versionId;
        _rules = rules.ToLookup(rule => (rule.SystemType, rule.ContentId));
    }

    public string VersionId { get; }

    // 현재 게임이 읽는 키만 검사한다. 별도 콘텐츠가 추가되어도 누락을 행 수로 상쇄할 수 없다.
    public static IEnumerable<(string System, string Content, IEnumerable<int> Levels)> RequiredLevels(string version)
    {
        var single = new[] { 0 };
        yield return ("buff", "buff_config", single);
        yield return ("buff", "buff_definitions", Enumerable.Range(1, 8));
        yield return ("buff", "buff_drop_rules", new[] { 1, 5, 15, 30, 50, 75, 99 });
        yield return ("buff", "buff_levels", from id in Enumerable.Range(1, 8)
                                             from level in Enumerable.Range(1, 5)
                                             select id * 10 + level);
        yield return ("codex", "codex_config", single);
        yield return ("codex", "codex_items", Enumerable.Range(1, 55));
        yield return ("currency", "currency_config", single);
        yield return ("enhancement", "enhance_combo_tiers", Enumerable.Range(0, version == "0.1.0" ? 5 : 7));
        yield return ("enhancement", "enhance_config", single);
        yield return ("enhancement", "enhance_costs", Enumerable.Range(0, 100));
        yield return ("enhancement", "enhance_level_deltas", Enumerable.Range(0, 8));
        yield return ("enhancement", "enhance_probabilities", Enumerable.Range(0, 100));
        yield return ("equipment", "equipment_config", single);
        yield return ("equipment", "equipment_definitions", Enumerable.Range(0, 21));
        yield return ("equipment", "equipment_grades", Enumerable.Range(0, 7));
        yield return ("equipment", "storage_config", single);
        yield return ("game_start", "forge_stage", Enumerable.Range(1, 8));
        yield return ("relic", "relic_config", single);
        yield return ("relic", "relic_effects", new[] { 11, 21, 31, 41, 51, 52, 61, 71, 81, 91, 101, 111, 121,
            131, 132, 141, 151, 161, 171, 172, 173, 181, 191, 192, 201, 202 });
        yield return ("relic", "relic_grades", Enumerable.Range(1, 3));
        yield return ("relic", "relics", Enumerable.Range(1, 20));
        yield return ("sale", "sell_config", single);
        yield return ("sale", "sell_price_table", Enumerable.Range(0, 100));
        yield return ("shop", "shop_config", single);
        yield return ("shop", "shop_probability_table", new[] { 0, 15, 30, 50, 75, 99 });
        yield return ("synergy", "synergies", Enumerable.Range(1, 6));
        yield return ("synergy", "synergy_config", single);
        yield return ("synergy", "synergy_effects", Enumerable.Range(1, 14));
    }

    public void ValidateRequiredLevels()
    {
        foreach (var (system, content, levels) in RequiredLevels(VersionId))
        {
            var rows = GetAll(system, content);
            if (!rows.Select(row => row.RuleLevel).SequenceEqual(levels) ||
                rows.Any(row => row.RuleData.ValueKind != JsonValueKind.Object || !row.RuleData.EnumerateObject().Any()))
            {
                throw new System.InvalidOperationException($"밸런스 {VersionId}의 규칙 구성이 올바르지 않습니다. {system}/{content}");
            }
        }
    }

    // 규칙 한 건을 기능의 DTO로 읽는다. 단계가 없는 규칙의 단계는 0이다.
    public T Get<T>(string systemType, string contentId, int ruleLevel = 0)
    {
        return Read<T>(GetAll(systemType, contentId).FirstOrDefault(rule => rule.RuleLevel == ruleLevel)
            ?? throw Missing(systemType, contentId, ruleLevel.ToString()));
    }

    // 같은 콘텐츠의 모든 단계를 낮은 단계부터 돌려준다.
    public IReadOnlyList<BalanceRuleDto> GetAll(string systemType, string contentId)
    {
        List<BalanceRuleDto> rules = _rules[(systemType, contentId)].OrderBy(rule => rule.RuleLevel).ToList();
        return rules.Count > 0 ? rules : throw Missing(systemType, contentId, "전체");
    }

    public static T Read<T>(BalanceRuleDto rule)
    {
        return rule.RuleData.Deserialize<T>();
    }

    // 규칙이 빠졌는데 기본값으로 진행하면 서버 계산과 어긋나므로 멈춘다.
    private KeyNotFoundException Missing(string systemType, string contentId, string ruleLevel)
    {
        return new KeyNotFoundException($"밸런스 {VersionId}에 규칙이 없습니다: {systemType}/{contentId}/{ruleLevel}");
    }
}
