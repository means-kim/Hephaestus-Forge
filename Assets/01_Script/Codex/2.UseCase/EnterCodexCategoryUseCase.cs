using Cysharp.Threading.Tasks;

public class EnterCodexCategoryUseCase
{
    private readonly CodexManager _manager;

    public EnterCodexCategoryUseCase(CodexManager manager)
    {
        _manager = manager;
    }

    public void Display(string category)
    {
        _manager.Display(category);
    }

    public UniTask FlushAsync()
    {
        return _manager.FlushAsync();
    }
}
