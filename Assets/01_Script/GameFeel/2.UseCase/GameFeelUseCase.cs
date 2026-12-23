using System;
using System.Threading;
using Cysharp.Threading.Tasks;

public sealed class GameFeelUseCase
{
    private readonly GameFeelManager _manager;
    private CancellationTokenSource _scope = new();
    private string _runId;

    public GameFeelUseCase(GameFeelManager manager)
    {
        _manager = manager;
    }

    public event Action<GameFeelPlan> Requested;
    public event Func<GameFeelPlan, CancellationToken, UniTask> Required;
    public event Action Cancelled;
    internal bool HasActiveRun => _runId != null;

    public void BeginRun(string runId)
    {
        if (_runId == runId)
        {
            return;
        }
        _runId = runId;
        _manager.BeginRun(runId);
        Cancel();
    }

    public void EndRun() => BeginRun(null);

    public void Cancel()
    {
        var previous = _scope;
        _scope = new CancellationTokenSource();
        try
        {
            previous.Cancel();
        }
        finally
        {
            previous.Dispose();
            Cancelled?.Invoke();
        }
    }

    public async UniTask<bool> PlayAsync(GameFeelInput input)
    {
        var plan = _manager.Register(input);
        if (plan == null)
        {
            return false;
        }
        var token = _scope.Token;
        var requested = Requested;
        if (requested != null)
        {
            foreach (Action<GameFeelPlan> show in requested.GetInvocationList())
            {
                token.ThrowIfCancellationRequested();
                show(plan);
            }
        }
        var required = Required;
        if (required != null)
        {
            foreach (Func<GameFeelPlan, CancellationToken, UniTask> play in required.GetInvocationList())
            {
                token.ThrowIfCancellationRequested();
                await play(plan, token).AttachExternalCancellation(token);
            }
        }
        token.ThrowIfCancellationRequested();
        return true;
    }
}
