using System.Collections.Generic;

public sealed class GameFeelManager
{
    private readonly HashSet<string> _seen = new();
    private string _runId;

    public void BeginRun(string runId)
    {
        if (_runId != runId)
        {
            _seen.Clear();
            _runId = runId;
        }
    }

    public GameFeelPlan Register(GameFeelInput input)
    {
        if (input == null || !input.Confirmed)
        {
            return null;
        }
        if (input.Restored || string.IsNullOrWhiteSpace(_runId))
        {
            return null;
        }
        if (input.RunId != _runId || string.IsNullOrWhiteSpace(input.RequestId))
        {
            return null;
        }
        return _seen.Add(input.RequestId) ? new GameFeelPlan(input) : null;
    }
}
