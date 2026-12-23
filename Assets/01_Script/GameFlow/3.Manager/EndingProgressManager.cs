using System;
using Cysharp.Threading.Tasks;

public class EndingProgressManager
{
    private static readonly string[] Phases = { "birth", "ending", "credits", "result" };
    private readonly RunResultManager _results;
    private readonly EndingProgressRepository _repository;
    private RunResultSummary _saving;
    private int _target;

    public EndingProgressManager(RunResultManager results, EndingProgressRepository repository)
    {
        _results = results;
        _repository = repository;
    }

    public event Action<string, string> Failed;

    public EndingPlayback Playback()
    {
        var current = _results.Current;
        if (current == null || current.CanChoose || current.Report.FinalState.Statistics == null
            || !current.CollectionPercent.HasValue)
        {
            return null;
        }
        return new EndingPlayback(current);
    }

    // 화면이 저장 응답보다 먼저 넘어가도 한 단계씩 보낸다. 재개 시 같은 단계는 보내지 않는다.
    public async UniTask AdvanceAsync(string runId, string phase)
    {
        var current = _results.Current;
        int target = Array.IndexOf(Phases, phase);
        if (current == null || current.Report.RunId != runId || current.CanChoose
            || target <= Array.IndexOf(Phases, current.Report.EndingPhase))
        {
            return;
        }
        if (_saving == current)
        {
            _target = Math.Max(_target, target);
            return;
        }

        _saving = current;
        _target = target;
        bool failed = false;
        try
        {
            while (current == _results.Current)
            {
                int step = Array.IndexOf(Phases, current.Report.EndingPhase);
                if (step >= _target)
                {
                    break;
                }
                var reply = await _repository.SaveAsync(runId, Phases[step + 1]);
                if (current != _results.Current)
                {
                    return;
                }
                var report = reply?.Result?.Report;
                if (reply?.Success != true || report?.Status != "cleared" || report.RunId != runId
                    || Array.IndexOf(Phases, report.EndingPhase) <= step || !_results.Receive(runId, report))
                {
                    failed = true;
                    break;
                }
                if (_results.Current?.Report != report || _saving != current)
                {
                    return;
                }
                current = _results.Current;
                _saving = current;
            }
        }
        catch (RequestAbandonedException)
        {
            failed = true;
        }
        finally
        {
            if (_saving == current)
            {
                _saving = null;
                if (failed && current == _results.Current)
                {
                    Failed?.Invoke(runId, Phases[_target]);
                }
            }
        }
    }
}
