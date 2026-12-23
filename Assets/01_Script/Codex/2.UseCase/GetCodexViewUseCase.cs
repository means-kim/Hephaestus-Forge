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
    public event Action Resumed
    {
        add => _manager.Resumed += value;
        remove => _manager.Resumed -= value;
    }

    public bool TakeReveal(string id) => _manager.TakeReveal(id);
    public string BadgeName(string id) => _manager.BadgeName(id);
    public CodexConfigDto Config => _manager.Config;
    public CodexGrowthDto Growth => _manager.Growth;

    public CodexGrowthRow[] GrowthRows(int highest)
    {
        return _manager.GrowthRows(highest);
    }

    public UniTask<CodexPage> ExecuteAsync(string category, int index)
    {
        return UniTask.FromResult(_manager.Page(category, index));
    }
}
