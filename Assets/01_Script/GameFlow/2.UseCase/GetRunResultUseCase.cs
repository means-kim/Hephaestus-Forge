using System;

public class GetRunResultUseCase
{
    private readonly RunResultManager _manager;

    public GetRunResultUseCase(RunResultManager manager)
    {
        _manager = manager;
    }

    public event Action Changed
    {
        add => _manager.Changed += value;
        remove => _manager.Changed -= value;
    }

    public RunResultSummary Execute() => _manager.Current;
}
