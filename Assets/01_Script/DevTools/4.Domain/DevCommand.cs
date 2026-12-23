#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;

// 서버 명령에 대상 계정이나 권한을 넣지 않는다.
public sealed class DevCommand
{
    private DevCommand(string action, string label, string hint = null)
    {
        Action = action;
        Label = label;
        Hint = hint;
    }

    public string Action { get; }
    public string Label { get; }
    public string Hint { get; }
    public bool IsQuery => Action is "probability" or "save" or "requests" or "reset";

    public Dictionary<string, string> Payload(string value) =>
        new() { ["action"] = Action, ["value"] = Hint == null ? "" : value.Trim() };

    public static DevCommand Reset { get; } = new("reset", "초기화 경고 열기");

    public static IReadOnlyList<DevCommand> All { get; } = new DevCommand[]
    {
        new("probability", "확률 계산"),
        new("save", "저장 확인"),
        new("requests", "전송 이력"),
        new("gold", "골드 지급", "지급량"),
        new("ether", "에테르 지급", "지급량"),
        new("level", "단계 지정", "0~99"),
        new("equipment", "장비 교체", "EQ-001 ~ EQ-020"),
        new("relic", "유물 지급", "R01 ~ R20"),
        new("synergy", "시너지 활성화", "S01 ~ S06, 필요한 유물을 빈 슬롯에 장착"),
        new("buff", "버프 지급", "B02:3 형식으로 종류와 레벨 입력"),
        new("force", "강화 결과 지정", "great_success / success / failure / slip / great_failure"),
        new("destroy", "강제 파괴"),
        new("game_over", "게임 오버"),
        new("ending", "엔딩 실행"),
        new("codex", "도감 전체 등록")
    };
}
#endif
