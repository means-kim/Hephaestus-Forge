using System.Collections.Generic;

public sealed class GameFeelManager
{
    private readonly HashSet<string> _seen = new();
    private string _runId;
    private string _historyRunId;

    public void BeginRun(string runId)
    {
        _runId = runId;
        // 타이틀로 나가는 동안에는 요청을 받지 않는다. 같은 회차를 이어 하면 마지막 요청도 이미 본 것이다.
        if (!string.IsNullOrWhiteSpace(runId) && _historyRunId != runId)
        {
            _seen.Clear();
            _historyRunId = runId;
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
