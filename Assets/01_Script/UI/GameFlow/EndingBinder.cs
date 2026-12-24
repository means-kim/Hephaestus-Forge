using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Phase = EndingSequence.Phase;

public sealed class EndingBinder : MonoBehaviour
{
    // 상세 영역은 글자 22pt로 여섯 줄까지 들어간다. 문단 사이를 비우지 않고 긴 문장은 뜻이 끊기는 곳에서 나눈다.
    public const string Description = "세상에 존재하는 모든 명검의 경지를 넘어선 끝에 완성된 검.\n" +
        "화려한 장식도, 신성한 문양도 사라진 그 모습은\n처음 모루 위에 올려놓았던 낡은 철검과 같았다.";
    public const string Quote = "이제야 알겠군. 내가 그토록 두드려 온 것은 쇳덩이가 아니었던 게야.";

    [SerializeField] private EndingView _view;
    [SerializeField] private FinalChallengeBinder _challenge;
    [SerializeField] private Button _retrySave;

    private GetRunResultUseCase _get;
    private AdvanceEndingUseCase _advance;
    private RequestStatusManager _requests;
    private string _runId;
    private bool _finished;
    private Func<string, UniTask> _afterDetail;

    public void Initialize(GetRunResultUseCase get, AdvanceEndingUseCase advance, RequestStatusManager requests,
        Func<string, UniTask> afterDetail = null)
    {
        Disconnect();
        _get = get;
        _advance = advance;
        _requests = requests;
        _afterDetail = afterDetail;
        _get.Changed += CheckResult;
        _advance.Failed += Failed;
        _view.Entered += Entered;
        _view.Finished += Finished;
        _retrySave.onClick.AddListener(Retry);
        _retrySave.gameObject.SetActive(false);
    }

    // 신규 성공은 공통 타격과 대장간 단계 반영 뒤, 복원은 check 처리 뒤에만 호출한다.
    public bool PlayClear() => Play(true);
    public bool Restore() => Play(false);

    private bool Play(bool fresh)
    {
        var playback = _advance.Playback();
        if (playback == null || !_view.isActiveAndEnabled)
        {
            return false;
        }
        if (_finished || _view.IsPlaying)
        {
            return _runId == playback.RunId;
        }
        Phase start = StartPhase(playback.Phase, fresh);
        if (start == Phase.Done)
        {
            return false;
        }

        _challenge.Stop();
        _runId = playback.RunId;
        _finished = false;
        long ms = playback.TotalPlayMs;
        string time = $"{ms / 3600000}시간 {ms / 60000 % 60}분 {ms / 1000 % 60}초";
        _view.Play(_requests, start, playback.Attempts, playback.Destroyed, time,
            playback.CollectionPercent.ToString("0.##"),
            Description, Quote, _runId, _afterDetail, waitForResult: true);
        return true;
    }

    public static Phase StartPhase(string phase, bool fresh) => (phase, fresh) switch
    {
        ("birth", true) => Phase.Birth,
        ("ending", false) => Phase.Story,
        ("credits", false) => Phase.Credits,
        _ => Phase.Done
    };

    private void Entered(Phase phase)
    {
        var playback = _advance.Playback();
        if (playback == null || playback.RunId != _runId)
        {
            return;
        }
        if (phase == Phase.Story && playback.Phase == "birth")
        {
            _advance.Story(_runId);
        }
        if (phase == Phase.Credits && playback.Phase != "credits")
        {
            _advance.Credits(_runId);
        }
    }

    private void Finished()
    {
        if (_runId == null || _finished)
        {
            return;
        }
        _finished = true;
        _advance.Finished(_runId);
    }

    private void Failed(string runId, string phase)
    {
        // 진행 중의 저장 실패는 다음 단계 저장이 이어받는다.
        if (_finished && runId == _runId)
        {
            _retrySave.gameObject.SetActive(true);
        }
    }

    private void Retry()
    {
        if (!_finished || !_retrySave.gameObject.activeSelf)
        {
            return;
        }
        _retrySave.gameObject.SetActive(false);
        _advance.Retry(_runId, "result");
    }

    private void CheckResult()
    {
        if (_runId == null)
        {
            return;
        }
        var result = _get.Execute();
        if (result?.Report.RunId == _runId && !result.CanChoose)
        {
            return;
        }
        _runId = null;
        _finished = false;
        _retrySave.gameObject.SetActive(false);
        _view.Stop();
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_get == null)
        {
            return;
        }
        _get.Changed -= CheckResult;
        _advance.Failed -= Failed;
        _get = null;
        _afterDetail = null;
        _runId = null;
        _finished = false;
        if (_retrySave != null)
        {
            _retrySave.onClick.RemoveListener(Retry);
            _retrySave.gameObject.SetActive(false);
        }
        if (_view != null)
        {
            _view.Entered -= Entered;
            _view.Finished -= Finished;
            _view.Stop();
        }
    }
}
