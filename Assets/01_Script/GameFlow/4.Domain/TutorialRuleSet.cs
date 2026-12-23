using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 밸런스 버전 하나의 안내 규칙. 안내는 서버 계산에 쓰이지 않으므로, 등록하지 않았거나 잘못된 버전은 기본 규칙으로 진행한다.
public class TutorialRuleSet
{
    public const string First = "T01";
    public const string Final = "T14";

    private const string FirstTrigger = "first_strike";
    private const string LevelTrigger = "level";
    private const string FinalTrigger = "final_ready";

    private static readonly Dictionary<string, TutorialTrigger> Triggers = new()
    {
        ["growth"] = TutorialTrigger.Growth,
        ["storage"] = TutorialTrigger.Storage,
        ["ether"] = TutorialTrigger.Ether,
        ["purchase"] = TutorialTrigger.Purchase,
        ["discovery"] = TutorialTrigger.Discovery,
        ["activation"] = TutorialTrigger.Activation,
        ["destruction"] = TutorialTrigger.Destruction,
        ["destruction_buff"] = TutorialTrigger.DestructionBuff,
        ["codex"] = TutorialTrigger.Codex
    };

    private readonly TutorialRuleDto[] _rules;

    private TutorialRuleSet(IEnumerable<TutorialRuleDto> rules, string error)
    {
        _rules = rules.OrderBy(rule => rule.DisplayOrder).ToArray();
        Error = error;
    }

    public static TutorialRuleSet Default { get; } = new(CreateDefault(), null);

    // 등록된 규칙을 쓰지 못한 이유. 정상이거나 등록하지 않았으면 null이다.
    public string Error { get; }

    public static TutorialRuleSet Read(BalanceRuleSet balance)
    {
        if (balance == null)
        {
            return Default;
        }
        try
        {
            var rules = balance.GetAll(TutorialRuleDto.SystemType, TutorialRuleDto.ContentId)
                .Select(BalanceRuleSet.Read<TutorialRuleDto>).ToArray();
            string error = Validate(rules);
            return error == null ? new TutorialRuleSet(rules, null) : Reject(balance, error);
        }
        catch (KeyNotFoundException)
        {
            // 안내 규칙을 등록하기 전의 버전이다.
            return Default;
        }
        catch (JsonException exception)
        {
            return Reject(balance, exception.Message);
        }
    }

    // 이번 결과로 조건을 채운 안내를 표시 순서대로 돌려준다. T01은 강화 응답만 시작하고 끝낸다.
    public IEnumerable<string> Find(TutorialTrigger triggers, int level, bool finalReady)
    {
        return _rules.Where(rule => IsMet(rule, triggers, level, finalReady)).Select(rule => rule.TutorialId);
    }

    public int GetOrder(string id) => Get(id)?.DisplayOrder ?? int.MaxValue;

    public string GetPresentationKey(string id) => Get(id)?.PresentationKey ?? id;

    private TutorialRuleDto Get(string id) => Array.Find(_rules, rule => rule.TutorialId == id);

    private static bool IsMet(TutorialRuleDto rule, TutorialTrigger triggers, int level, bool finalReady)
    {
        return rule.Trigger switch
        {
            FirstTrigger => false,
            LevelTrigger => level >= rule.RequiredLevel,
            FinalTrigger => finalReady,
            _ => triggers.HasFlag(Triggers[rule.Trigger])
        };
    }

    private static TutorialRuleSet Reject(BalanceRuleSet balance, string error)
    {
        return new TutorialRuleSet(CreateDefault(), $"밸런스 {balance.VersionId}의 안내 규칙 대신 기본 규칙을 씁니다. {error}");
    }

    private static string Validate(TutorialRuleDto[] rules)
    {
        var ids = Default._rules.Select(rule => rule.TutorialId).ToArray();
        if (!rules.Select(rule => rule.TutorialId).OrderBy(id => id, StringComparer.Ordinal).SequenceEqual(ids))
        {
            return "T01~T14가 하나씩 있어야 합니다.";
        }
        if (rules.Select(rule => rule.DisplayOrder).Distinct().Count() != rules.Length)
        {
            return "display_order가 겹칩니다.";
        }
        if (rules.OrderBy(rule => rule.DisplayOrder).First().TutorialId != First)
        {
            return "T01이 첫 순서여야 합니다.";
        }
        var invalid = Array.Find(rules, rule => !IsValid(rule) || !ids.Contains(rule.PresentationKey));
        return invalid == null ? null : $"{invalid.TutorialId}의 조건이나 연출 키가 올바르지 않습니다.";
    }

    // 첫 강화와 최종 강화 안내는 전용 진행을 쓰므로 조건을 바꿀 수 없다.
    private static bool IsValid(TutorialRuleDto rule)
    {
        if (rule.Trigger == LevelTrigger)
        {
            return rule.TutorialId is not (First or Final) && rule.RequiredLevel is >= 1 and <= 99;
        }
        if (rule.RequiredLevel != 0)
        {
            return false;
        }
        return rule.TutorialId switch
        {
            First => rule.Trigger == FirstTrigger,
            Final => rule.Trigger == FinalTrigger,
            _ => rule.Trigger != null && Triggers.ContainsKey(rule.Trigger)
        };
    }

    private static IEnumerable<TutorialRuleDto> CreateDefault()
    {
        var conditions = new (string Trigger, int Level)[]
        {
            (FirstTrigger, 0), (LevelTrigger, 5), ("growth", 0), (LevelTrigger, 15), (LevelTrigger, 15),
            ("storage", 0), ("ether", 0), ("purchase", 0), ("discovery", 0), ("activation", 0),
            ("destruction", 0), ("destruction_buff", 0), ("codex", 0), (FinalTrigger, 0)
        };
        return conditions.Select((condition, index) => new TutorialRuleDto
        {
            TutorialId = $"T{index + 1:00}",
            DisplayOrder = index + 1,
            Trigger = condition.Trigger,
            RequiredLevel = condition.Level,
            PresentationKey = $"T{index + 1:00}"
        });
    }
}
