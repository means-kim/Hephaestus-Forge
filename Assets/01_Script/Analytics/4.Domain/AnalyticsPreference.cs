// 참여 상태와 서버에 저장하는 값을 서로 바꾼다.
public static class AnalyticsPreference
{
    // 지금 보여 주는 안내문의 버전. 안내문이나 상세 내용을 바꾸면 함께 바꾼다.
    public const string NoticeVersion = "2026-12-23";

    // 알 수 없는 값이면 수집하지 않도록 선택 전으로 본다.
    public static AnalyticsParticipation Parse(AnalyticsPreferenceDto preference)
    {
        return preference?.ParticipationStatus switch
        {
            "accepted" => AnalyticsParticipation.Accepted,
            "declined" => AnalyticsParticipation.Declined,
            _ => AnalyticsParticipation.Pending
        };
    }

    public static string ToStatus(bool isAccepted)
    {
        return isAccepted ? "accepted" : "declined";
    }
}
