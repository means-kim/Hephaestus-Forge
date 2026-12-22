using System;
using Cysharp.Threading.Tasks;

public class GetCodexViewUseCase
{
    private readonly CodexManager _manager;

    public GetCodexViewUseCase(CodexManager manager)
    {
        _manager = manager;
    }

    public event Action Changed
    {
        add => _manager.Changed += value;
        remove => _manager.Changed -= value;
    }

    public int Unread => _manager.Unread;

    public UniTask<CodexPage> ExecuteAsync(string category, int index)
    {
        return UniTask.FromResult(_manager.Page(category, index));
    }
}
