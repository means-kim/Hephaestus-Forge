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
