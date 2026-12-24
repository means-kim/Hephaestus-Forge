using Cysharp.Threading.Tasks;

public class OpenCodexUseCase
{
    private readonly CodexManager _manager;
    private CodexPresentation _cover;

    public OpenCodexUseCase(CodexManager manager)
    {
        _manager = manager;
    }

    public bool IsOpen => _manager.IsOpen;
    public bool ReadingSuspended => _manager.ReadingSuspended;

    public void SyncPause(bool paused, bool available)
    {
        if (!paused && !available)
        {
            Close();
            return;
        }
        if (paused)
        {
            PauseCover();
        }
        _manager.SuspendReading(paused);
    }

    public string LastCategory => _manager.LastCategory;
    public bool CoverSeen => _manager.CoverSeen;
    public float CoverSeconds => _manager.Config.CoverSeconds;

    public UniTask<bool> ExecuteAsync()
    {
        return UniTask.FromResult(_manager.Open());
    }

    // 숨김 동안 프레임이 없어도 복귀 첫 프레임에 이탈 시간을 더하지 않는다.
    public void PauseCover() => _cover?.FractionAt(0, false);

    public bool AdvanceCover(double now, bool visible)
    {
        if (!visible || ReadingSuspended)
        {
            PauseCover();
            return false;
        }
        if (_cover == null || _cover.FractionAt(now, true) < 1)
        {
            return false;
        }
        _cover = null;
        return true;
    }

    public void MarkCover()
    {
        _cover = new CodexPresentation { Seconds = CoverSeconds };
        _manager.MarkCover();
    }

    public void Close()
    {
        _cover = null;
        _manager.Close();
    }
}
