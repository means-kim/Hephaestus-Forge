using System;

// 참여 상태와 서버에 저장하는 값을 서로 바꾼다.
public static class AnalyticsPreference
{
    // 지금 보여 주는 안내문의 버전. 안내문이나 상세 내용을 바꾸면 함께 바꾼다.
    public const string NoticeVersion = "2026-12-23";

    // 수집 항목을 마지막으로 바꾼 안내문의 버전. 수집 항목을 바꿀 때만 NoticeVersion과 같게 올린다.
    // 이보다 옛 안내문을 보고 고른 사람에게는 다시 묻는다.
    public const string ItemsVersion = "2026-12-23";

    // 알 수 없는 값이거나 수집 항목이 바뀌기 전의 선택이면 수집하지 않도록 선택 전으로 본다.
    public static AnalyticsParticipation Parse(AnalyticsPreferenceDto preference)
    {
        // 버전은 YYYY-MM-DD라서 글자 순서가 날짜 순서와 같다.
        if (string.CompareOrdinal(preference?.NoticeVersion, ItemsVersion) < 0)
        {
            return AnalyticsParticipation.Pending;
        }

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
