using System.Text.RegularExpressions;

// 로그인 ID의 형식을 검사하고 내부 인증 식별자로 바꾼다.
public static class LoginId
{
    // 실제 이메일이 아니다. Supabase Auth에 넘길 때만 쓰는 예약 도메인이다.
    private const string AuthDomain = "hephaestus.invalid";
    private const string Pattern = @"\A[A-Za-z0-9]{4,16}\z";

    public static bool IsValid(string loginId)
    {
        return Regex.IsMatch(loginId, Pattern);
    }

    // 대소문자를 구분하지 않도록 소문자로 바꾼다.
    public static string ToAuthIdentifier(string loginId)
    {
        if (!IsValid(loginId))
        {
            throw new AuthFailureException(AuthFailure.InvalidLoginId);
        }

        return $"{loginId.ToLowerInvariant()}@{AuthDomain}";
    }
}
