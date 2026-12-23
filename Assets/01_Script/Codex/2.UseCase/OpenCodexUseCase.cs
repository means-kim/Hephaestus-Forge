using Cysharp.Threading.Tasks;

public class OpenCodexUseCase
{
    private readonly CodexManager _manager;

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
        _manager.SuspendReading(paused);
    }

    public string LastCategory => _manager.LastCategory;
    public bool CoverSeen => _manager.CoverSeen;
    public float CoverSeconds => _manager.Config.CoverSeconds;

    public UniTask<bool> ExecuteAsync()
    {
        return UniTask.FromResult(_manager.Open());
    }

    public void MarkCover()
    {
        _manager.MarkCover();
    }

    public void Close()
    {
        _manager.Close();
    }
}
