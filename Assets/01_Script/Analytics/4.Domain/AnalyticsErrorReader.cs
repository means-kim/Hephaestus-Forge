using System;
using System.Linq;
using System.Text.RegularExpressions;

// 예외 로그에서 예외 형식과 오류가 난 기능만 꺼낸다. 문구와 호출 스택은 돌려주지 않는다.
public static class AnalyticsErrorReader
{
    public const string AnalyticsSystem = "analytics";

    private const string Unknown = "unknown";

    // 다시 던진 예외의 줄이다. 뒤에 문구가 붙으므로 기능을 찾을 때는 읽지 않는다.
    private const string Rethrow = "Rethrow as ";

    // 서버가 받는 글자 수
    private const int MaxLength = 32;

    // 플레이어가 타이틀을 골랐거나 세션이 끝난 것이다. 통신 기록에 이미 있다.
    private static readonly string[] ExpectedTypes = { nameof(RequestAbandonedException), nameof(AuthFailureException) };

    // 클래스 이름에 든 말로 기능을 정한다. 위에 있는 것이 먼저다.
    private static readonly (string Word, string System)[] Systems =
    {
        ("GameFeel", "game_feel"), ("Synergy", "synergy"), ("Relic", "relic"), ("Shop", "shop"), ("Storage", "storage"),
        ("Codex", "codex"), ("Buff", "buff"), ("Sell", "sale"), ("Sale", "sale"), ("Equipment", "equipment"),
        ("Enhance", "enhancement"), ("Currency", "currency"), ("Gold", "currency"), ("Ether", "currency"),
        ("Tutorial", "tutorial"), ("Save", "save"), ("Ending", "game_flow"), ("Forge", "game_flow"),
        ("GameOver", "game_flow"), ("Pause", "game_flow"), ("Title", "game_flow"), ("Run", "game_flow")
    };

    public static bool IsExpected(string condition, string stackTrace)
    {
        string type = ReadType(condition);
        return ExpectedTypes.Any(expected => type == expected || stackTrace.Contains(Rethrow + expected));
    }

    // 로그는 "형식: 문구" 모양이다. 문구를 형식으로 잘못 읽지 않도록 예외 이름처럼 끝나는 것만 받는다.
    public static string ReadType(string condition)
    {
        string type = Regex.Match(condition, @"^((?:[A-Za-z]\w*)?(?:Exception|Error))(?:`\d+)?(?::|\s*$)", RegexOptions.ECMAScript).Groups[1].Value;
        return type.Length is 0 or > MaxLength ? Unknown : type;
    }

    // 예외가 난 곳에 가장 가까운 기능을 고른다. 빌드에 호출 스택이 없으면 unknown이다.
    public static string ReadSystem(string stackTrace)
    {
        string[] classes = stackTrace.Split('\n').Where(line => !line.StartsWith(Rethrow))
            .SelectMany(line => Regex.Matches(line, @"[A-Za-z_]\w*(?=[.:+/])").Cast<Match>())
            .Select(match => match.Value).Where(IsGameClass).ToArray();
        if (classes.Length == 0)
        {
            return Unknown;
        }

        // 분석이 낸 오류는 다시 분석으로 보내지 않으므로 따로 알린다.
        if (classes[0].Contains("Analytics"))
        {
            return AnalyticsSystem;
        }

        return classes.Select(FindSystem).FirstOrDefault(system => system != null) ?? "other";
    }

    private static bool IsGameClass(string name)
    {
        Type type = typeof(AnalyticsErrorReader).Assembly.GetType(name);
        return type != null && !typeof(Exception).IsAssignableFrom(type);
    }

    private static string FindSystem(string className)
    {
        return Systems.FirstOrDefault(entry => className.Contains(entry.Word)).System;
    }
}
