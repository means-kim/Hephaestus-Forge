using Cysharp.Threading.Tasks;

public class NavigateCodexLinkUseCase
{
    private readonly CodexManager _manager;

    public NavigateCodexLinkUseCase(CodexManager manager)
    {
        _manager = manager;
    }

    public CodexCard[] Related(string id)
    {
        return _manager.Related(id);
    }

    public UniTask<CodexPage> ExecuteAsync(string origin, string target)
    {
        return UniTask.FromResult(_manager.Follow(origin, target));
    }
}
