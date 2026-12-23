// 로그인마다 새 세션을 연다. 회차 전환은 시청 기록에 영향을 주지 않는다.
public class BuffPresentationManager
{
    private bool _pendingNormal;
    private bool _pendingSpecial;

    public int Session { get; private set; }
    public bool Normal { get; private set; }
    public bool Special { get; private set; }
    public bool Active { get; private set; }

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
        Normal = Special = false;
        _pendingNormal = _pendingSpecial = false;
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

    public BuffPresentationDto Changes()
    {
        if (!_pendingNormal && !_pendingSpecial)
        {
            return null;
        }
        return new BuffPresentationDto { Normal = _pendingNormal, Special = _pendingSpecial };
    }
}
