using System;
using Cysharp.Threading.Tasks;

public class AdvanceEndingUseCase
{
    private readonly EndingProgressManager _progress;

    public AdvanceEndingUseCase(EndingProgressManager progress)
    {
        _progress = progress;
    }

    public event Action<string, string> Failed
    {
        add => _progress.Failed += value;
        remove => _progress.Failed -= value;
    }

    public EndingPlayback Playback() => _progress.Playback();
    public void Story(string runId) => Retry(runId, "ending");
    public void Credits(string runId) => Retry(runId, "credits");
    public void Finished(string runId) => Retry(runId, "result");
    public void Retry(string runId, string phase) => _progress.AdvanceAsync(runId, phase).Forget();
}
