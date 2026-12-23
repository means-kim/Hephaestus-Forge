#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public sealed class DevToolsUseCase
{
    private readonly DevToolsManager _manager;

    public DevToolsUseCase(DevToolsManager manager) => _manager = manager;

    public bool IsDeveloper => _manager.IsDeveloper;
    public UniTask RequestResetAsync() => _manager.RequestResetAsync();
    public bool Available => _manager.Available;
    public bool Busy => _manager.Busy;
    public bool Opened => _manager.Opened;
    public string Output => _manager.Output;
    public IReadOnlyList<DevCommand> Commands => DevCommand.All;

    public event Action ResetWarningRequested
    {
        add => _manager.ResetWarningRequested += value;
        remove => _manager.ResetWarningRequested -= value;
    }

    public void Open() => _manager.Open();
    public void Close() => _manager.Close();

    public void RefreshSession()
    {
        if (Opened && !_manager.IsCurrent())
        {
            Close();
        }
    }

    public UniTask ExecuteAsync(int index, string value) => _manager.ExecuteAsync(Commands[index], value);
}
#endif
