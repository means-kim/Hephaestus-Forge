// 로그인마다 새 세션을 연다. 회차 전환은 시청 기록에 영향을 주지 않는다.
public class BuffPresentationManager
{
    private bool _pendingNormal;
    private bool _pendingSpecial;

    public int Session { get; private set; }
    public bool Normal { get; private set; }
    public bool Special { get; private set; }
    public bool Active { get; private set; }

    // 회차 조회에서 시청 이력을 돌려준 서버만 저장도 받는다. 옛 서버는 모르는 키를 버리고도 성공을 돌려준다.
    public bool IsServerReady { get; private set; }

    public int BeginAccount()
    {
        EndAccount();
        Active = true;
        return Session;
    }

    public void EndAccount()
    {
        Session++;
        Active = false;
        IsServerReady = false;
        Normal = Special = false;
        _pendingNormal = _pendingSpecial = false;
    }

    public void Restore(int session, BuffPresentationDto state)
    {
        if (!Active || session != Session)
        {
            return;
        }
        IsServerReady = true;
        Confirm(session, state);
    }

    // 조회와 저장 응답 모두 확정된 true만 합친다.
    public void Confirm(int session, BuffPresentationDto state)
    {
        if (!Active || session != Session)
        {
            return;
        }
        if (state?.Normal == true)
        {
            Normal = true;
            _pendingNormal = false;
        }
        if (state?.Special == true)
        {
            Special = true;
            _pendingSpecial = false;
        }
    }

    public void Complete(int session, bool special)
    {
        if (!Active || session != Session)
        {
            return;
        }
        if (special)
        {
            _pendingSpecial |= !Special;
            Special = true;
        }
        else
        {
            _pendingNormal |= !Normal;
            Normal = true;
        }
    }

    // 저장할 수 있는 변경분만 돌려준다. 지원을 확인하기 전의 완료는 보류분에 남는다.
    public BuffPresentationDto SavableChanges() => IsServerReady ? Changes() : null;

    public BuffPresentationDto Changes()
    {
        if (!_pendingNormal && !_pendingSpecial)
        {
            return null;
        }
        return new BuffPresentationDto { Normal = _pendingNormal, Special = _pendingSpecial };
    }
}
