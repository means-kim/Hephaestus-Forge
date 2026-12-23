using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 밸런스 버전 하나의 대장간 연출 키. 연출은 서버 계산에 쓰이지 않으므로, 키가 없거나 잘못된 버전은 단계 번호와 같은 배경을 쓴다.
public class ForgeStageRuleSet
{
    // 확정된 배경 키. 순서가 화면과 소리가 받는 연출 번호 1~8이다.
    private static readonly string[] Keys = { "BG01", "BG02", "BG03", "BG04", "BG05", "BG06", "BG07", "BG08" };

    private readonly int[] _presentations;

    private ForgeStageRuleSet(int[] presentations, string error)
    {
        _presentations = presentations;
        Error = error;
    }

    public static ForgeStageRuleSet Default { get; } = new(CreateDefault(), null);

    // 등록된 키를 쓰지 못한 이유. 정상이거나 등록하지 않았으면 null이다.
    public string Error { get; }

    public static ForgeStageRuleSet Read(BalanceRuleSet balance)
    {
        if (balance == null)
        {
            return Default;
        }
        try
        {
            var rows = balance.GetAll(ForgeStageRuleDto.SystemType, ForgeStageRuleDto.ContentId);
            var keys = rows.Select(row => BalanceRuleSet.Read<ForgeStageRuleDto>(row).PresentationKey).ToArray();
            if (keys.All(key => key == null))
            {
                // 연출 키를 등록하기 전의 버전이다.
                return Default;
            }
            var presentations = keys.Select(key => Array.IndexOf(Keys, key) + 1).ToArray();
            bool hasStages = rows.Select(row => row.RuleLevel).SequenceEqual(CreateDefault());
            string error = hasStages ? Validate(presentations) : "1~8단계가 하나씩 있어야 합니다.";
            return error == null ? new ForgeStageRuleSet(presentations, null) : Reject(balance, error);
        }
        catch (KeyNotFoundException)
        {
            return Default;
        }
        catch (JsonException exception)
        {
            return Reject(balance, exception.Message);
        }
    }

    // 회차의 대장간 단계를 화면과 소리가 쓸 연출 번호로 바꾼다. 범위를 벗어난 단계는 그대로 돌려준다.
    public int GetPresentation(int stage)
    {
        return stage >= 1 && stage <= _presentations.Length ? _presentations[stage - 1] : stage;
    }

    private static string Validate(int[] presentations)
    {
        if (presentations.Contains(0))
        {
            return "presentation_key는 BG01~BG08이어야 합니다.";
        }
        // 대장간은 회차 안에서 이전 모습으로 돌아가지 않는다.
        if (!presentations.OrderBy(presentation => presentation).SequenceEqual(presentations))
        {
            return "뒤 단계가 앞 단계보다 이른 배경을 쓸 수 없습니다.";
        }
        // BG08은 최종 성공을 알리는 전용 연출이라 +100에서만 쓴다.
        return Array.IndexOf(presentations, Keys.Length) == Keys.Length - 1 ? null : "BG08은 8단계에만 써야 합니다.";
    }

    private static ForgeStageRuleSet Reject(BalanceRuleSet balance, string error)
    {
        return new ForgeStageRuleSet(CreateDefault(), $"밸런스 {balance.VersionId}의 대장간 연출 키 대신 기본값을 씁니다. {error}");
    }

    private static int[] CreateDefault() => Enumerable.Range(1, Keys.Length).ToArray();
}
