// 분석 참여 안내 문구. 내용을 바꾸면 AnalyticsPreference.NoticeVersion도, 수집 항목을 바꾸면 ItemsVersion도 바꾼다.
public static class AnalyticsText
{
    public const string Title = "플레이 데이터 수집에 참여하시겠습니까?";

    public const string Body =
        "더 나은 게임을 만들기 위해 강화 결과, 재화 사용, 플레이 시간, 게임 진행 기록 및 오류 정보를 수집합니다.\n\n"
        + "수집된 원본 데이터는 테스트 종료 후 30일간 보관하며, 이후 개인을 식별하기 어려운 통계 자료만 보관합니다.\n\n"
        + "참여하지 않아도 모든 게임 기능을 이용할 수 있으며, 타이틀 화면에서 언제든 변경할 수 있습니다.";

    public const string DetailTitle = "플레이 데이터 수집 상세 안내";

    public const string Detail =
        "<b>수집 목적</b>\n강화 확률과 경제 균형, 진행과 이탈 구간, 통신 성능을 확인하고 게임을 개선합니다.\n\n"
        + "<b>수집 항목</b>\n강화 결과, 재화 사용, 플레이 시간, 게임 진행 기록, 화면 이용과 조작 방식, 통신 상태와 오류 정보\n\n"
        + "<b>분석용 ID</b>\n로그인 ID 대신 서버가 따로 만든 분석용 ID로 기록을 구분합니다.\n\n"
        + "<b>수집하지 않는 정보</b>\n로그인 ID, 비밀번호, 인증 정보, 마우스 이동 경로, 모든 버튼의 클릭 기록\n\n"
        + "<b>보관과 삭제</b>\n원본은 테스트 종료 후 30일간 보관한 뒤 삭제하고, 개인을 식별하기 어려운 통계만 남깁니다.\n\n"
        + "<b>변경과 철회</b>\n타이틀 화면에서 언제든 바꿀 수 있습니다. 철회하면 수집을 바로 멈추고 아직 보내지 않은 기록은 버립니다. "
        + "이미 전송된 원본은 처음 정한 만료일까지 보관합니다.";

    public const string Saving = "저장하는 중입니다.";

    public const string Failed = "선택을 저장하지 못했습니다. 다시 시도해 주세요.";

    public const string DeclineFailed = "수집은 멈췄지만 서버에 저장하지 못했습니다. 다시 시도해 주세요.";

    public static string GetSettingsLabel(AnalyticsParticipation status)
    {
        return status == AnalyticsParticipation.Accepted ? "분석 참여 켜짐" : "분석 참여 꺼짐";
    }

    public static string GetStatus(AnalyticsParticipation status)
    {
        return status switch
        {
            AnalyticsParticipation.Accepted => "현재 상태: 켜짐 (참여 중)",
            AnalyticsParticipation.Declined => "현재 상태: 꺼짐 (참여하지 않음)",
            _ => "현재 상태: 꺼짐 (미선택)"
        };
    }
}
