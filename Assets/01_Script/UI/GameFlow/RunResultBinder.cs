using System;
using UnityEngine;

public sealed class RunResultBinder : MonoBehaviour
{
    [SerializeField] private RunResultView _result;
    [SerializeField] private RunOpeningView _opening;

    private GetRunResultUseCase _get;
    private ChooseRunResultUseCase _choose;
    private RunVersion _version;
    private RequestStatusManager _requests;
    private string _retry;

    public event Action ReturnedToTitle;

    public void Initialize(GetRunResultUseCase get, ChooseRunResultUseCase choose,
        GetRelicInfoUseCase relics, GetSynergyInfoUseCase synergies, RunVersion version, RequestStatusManager requests)
    {
        Disconnect();
        _get = get;
        _choose = choose;
        _version = version;
        _requests = requests;
        _result.Initialize(get, id => relics.GetRelic(id).Name, id => synergies.GetSynergy(id).Name);
        _result.RetryRequested += Retry;
        _result.TitleRequested += _choose.Title;
        _choose.Failed += Failed;
        _choose.ReturnedToTitle += Return;
        _get.Changed += CheckRetry;
    }

    private void Retry(string runId)
    {
        _retry = runId;
        _choose.Retry(runId);
    }

    private void Failed(string runId)
    {
        if (_retry == runId)
        {
            _retry = null;
        }
        if (_result != null)
        {
            _result.OnRequestFailed(runId);
        }
    }

    private void Return() => ReturnedToTitle?.Invoke();

    private void CheckRetry()
    {
        if (_retry == null)
        {
            return;
        }
        var current = _get.Execute();
        if (current?.Report.RunId == _retry)
        {
            return;
        }
        // 확인 성공으로 이전 결과가 사라지고 새 회차까지 적용된 경우만 재생한다.
        string previous = _retry;
        _retry = null;
        if (current == null && IsNewRun(previous, _version.RunId))
        {
            if (_opening != null)
            {
                _opening.Play(_requests, true);
            }
        }
    }

    public static bool IsNewRun(string previous, string active) =>
        !string.IsNullOrEmpty(active) && active != previous;

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_get == null)
        {
            return;
        }
        _retry = null;
        _get.Changed -= CheckRetry;
        if (_result != null)
        {
            _result.RetryRequested -= Retry;
            _result.TitleRequested -= _choose.Title;
        }
        _choose.Failed -= Failed;
        _choose.ReturnedToTitle -= Return;
        _get = null;
    }
}
