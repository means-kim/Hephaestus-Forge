using System;
using Cysharp.Threading.Tasks;

// 결과 선택은 진행 중인 회차를 교체하지 않는다. 종료 처리와 연출을 마친 뒤에만 받는다.
public class RunResultChoiceManager
{
    private readonly RunResultManager _results;
    private readonly RunManager _runs;
    private readonly RunVersion _version;
    private readonly GameFlowRepository _repository;
    private readonly Func<RunEntryDto, RunResultDto> _read;
    private RunResultSummary _pending;

    public RunResultChoiceManager(RunResultManager results, RunManager runs, RunVersion version,
        GameFlowRepository repository, Func<RunEntryDto, RunResultDto> read)
    {
        _results = results;
        _runs = runs;
        _version = version;
        _repository = repository;
        _read = read ?? throw new ArgumentNullException(nameof(read));
    }

    public event Action<string> Failed;
    public event Action ReturnedToTitle;

    public void ReceiveEnd(string runId, RunEntryDto entry)
    {
        if (entry != null)
        {
            _results.Receive(runId, _read(entry));
        }
    }

    public void RestoreCheck(RunEntryDto entry)
    {
        var report = _read(entry);
        if (report != null && report.RunId != entry.Run?.RunId)
        {
            throw new ArgumentException("조회한 회차와 결과가 다릅니다.");
        }

        // 같은 종료 단계의 기록은 고정값이다. 교체하면 진행 중인 저장 응답이 무효가 된다.
        var current = _results.Current?.Report;
        if (report != null && current != null && report.RunId == current.RunId
            && report.Status == current.Status && report.EndingPhase == current.EndingPhase)
        {
            return;
        }
        _results.Restore(report);
    }

    public async UniTask<bool> ChooseAsync(string runId, bool retry)
    {
        var current = _results.Current;
        if (current?.CanChoose != true || current.Report.RunId != runId)
        {
            return false;
        }
        if (_pending != null)
        {
            // 같은 화면의 중복 선택은 잠금을 유지한다. 재접속한 화면은 다시 누를 수 있어야 한다.
            if (_pending != current)
            {
                Failed?.Invoke(runId);
            }
            return false;
        }
        if (_runs.IsPlaying || _version.RunId != null)
        {
            Failed?.Invoke(runId);
            return false;
        }

        _pending = current;
        bool success = false;
        try
        {
            try
            {
                if (retry)
                {
                    await _runs.StartAsync();
                    success = StartedNewRun(runId);
                }
                else
                {
                    var reply = await _repository.ConfirmResultAsync(runId);
                    success = reply?.Success == true && Confirmed(reply.Result, runId);
                }
            }
            catch (RequestAbandonedException)
            {
                // 응답만 잃었을 수 있다. start_game이나 confirmed를 새 요청으로 반복하지 않는다.
                if (_results.Current != current)
                {
                    return false;
                }
                success = await RecoverAsync(current, retry);
            }

            if (!success || _results.Current != current)
            {
                success = false;
                return false;
            }
            _results.Acknowledge(runId);
            if (!retry)
            {
                ReturnedToTitle?.Invoke();
            }
            return true;
        }
        catch (Exception error) when (error is RunRejectedException or RequestAbandonedException)
        {
            return false;
        }
        finally
        {
            _pending = null;
            if (!success && _results.Current == current)
            {
                Failed?.Invoke(runId);
            }
        }
    }

    private async UniTask<bool> RecoverAsync(RunResultSummary current, bool retry)
    {
        string runId = current.Report.RunId;
        var entry = await _runs.CheckAsync();
        // 로그아웃 후 같은 회차를 다시 조회해도 이전 세션의 재도전을 이어받지 않는다.
        if (_results.Current != current)
        {
            return false;
        }
        if (!retry)
        {
            return Confirmed(entry, runId);
        }
        if (!entry.HasRunInProgress || entry.Run.RunId == runId)
        {
            return false;
        }
        await _runs.ResumeAsync();
        return StartedNewRun(runId) && _runs.Run.RunId == entry.Run.RunId;
    }

    private bool StartedNewRun(string runId)
    {
        return _runs.IsPlaying && _runs.Run.RunId != runId;
    }

    private bool Confirmed(RunEntryDto entry, string runId)
    {
        if (entry?.Run?.RunId != runId || entry.HasRunInProgress)
        {
            return false;
        }
        return _read(entry) == null;
    }
}
