using System.Collections.Generic;

// +99 최종 도전의 긴 진입 연출을 계정마다 한 번만 보여 준다.
// 서버에 저장할 항목이 정해지기 전이라 이 실행 동안만 기억한다.
public class WatchFinalChallengeUseCase
{
    private readonly AuthManager _authManager;
    private readonly HashSet<string> _seenLoginIds = new();

    public WatchFinalChallengeUseCase(AuthManager authManager)
    {
        _authManager = authManager;
    }

    public bool HasSeen()
    {
        return _seenLoginIds.Contains(GetLoginId());
    }

    public void MarkSeen()
    {
        _seenLoginIds.Add(GetLoginId());
    }

    private string GetLoginId()
    {
        return _authManager.Player?.Profile?.LoginId ?? "";
    }
}
