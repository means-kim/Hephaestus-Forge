using System;
using Cysharp.Threading.Tasks;

public class SaveScreenUseCase
{
    private readonly SaveScreenManager _manager;

    public SaveScreenUseCase(SaveScreenManager manager)
    {
        _manager = manager;
    }

    public event Action Changed
    {
        add => _manager.Changed += value;
        remove => _manager.Changed -= value;
    }

    public SaveScreenState State => _manager.State;
    public string Message => _manager.Message;
    public float Progress => _manager.Progress;
    public void Warn() => _manager.Warn();
    public void BeginHold() => _manager.BeginHold();
    public void Release() => _manager.Release();
    public void Cancel() => _manager.Cancel();
    public void Disconnect() => _manager.Disconnect();
    public void Confirm() => _manager.Confirm();
    public UniTask TickAsync() => _manager.TickAsync();
}
