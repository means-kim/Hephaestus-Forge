using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RunResultView : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _title;
    [SerializeField] private TMP_Text _headline;
    [SerializeField] private TMP_Text _details;
    [SerializeField] private TMP_Text _growth;
    [SerializeField] private TMP_Text _ending;
    [SerializeField] private TMP_Text _farewell;
    [SerializeField] private GameObject _mythDecoration;
    [SerializeField] private Image _ember;
    [SerializeField] private Sprite _firstSword;
    [SerializeField] private GameObject _overview;
    [SerializeField] private Button _overviewTab;
    [SerializeField] private Button _detailsTab;
    [SerializeField] private RetryButton _retry;
    [SerializeField] private Button _toTitle;

    private GetRunResultUseCase _get;
    private Func<string, string> _relic;
    private Func<string, string> _synergy;
    private readonly ResultChoice _choice = new();
    private ScrollRect _scroll;
    private Action<string> _retryRequested;
    private Action<string> _titleRequested;

    // Binder는 Initialize 이후에 연결되므로 이미 복원된 결과도 구독 시점에 갱신한다.
    public event Action<string> RetryRequested
    {
        add { _retryRequested += value; RefreshButtons(); }
        remove { _retryRequested -= value; RefreshButtons(); }
    }

    public event Action<string> TitleRequested
    {
        add { _titleRequested += value; RefreshButtons(); }
        remove { _titleRequested -= value; RefreshButtons(); }
    }

    private void Awake()
    {
        _overviewTab.onClick.AddListener(() => ShowDetails(false));
        _detailsTab.onClick.AddListener(() => ShowDetails(true));
        _retry.onClick.AddListener(() => Choose(_retryRequested));
        _toTitle.onClick.AddListener(() => Choose(_titleRequested));
    }

    private void OnEnable() => RefreshButtons();

    private void OnDisable() => RefreshButtons();

    public void Initialize(GetRunResultUseCase get, Func<string, string> relic, Func<string, string> synergy)
    {
        if (_get != null)
        {
            _get.Changed -= Refresh;
        }
        _get = get;
        _scroll = _details.GetComponentInParent<ScrollRect>(true);
        _relic = relic;
        _synergy = synergy;
        _get.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_get != null)
        {
            _get.Changed -= Refresh;
        }
    }

    private void Refresh()
    {
        var result = _get.Execute();
        if (result?.CanChoose != true)
        {
            _choice.Show(null);
            _panel.SetActive(false);
            RefreshButtons();
            return;
        }

        bool sameRun = _choice.RunId == result.Report.RunId;
        _choice.Show(result.Report.RunId);
        var text = new RunResultText(result);
        _title.text = text.Title;
        string headline = text.Headline;
        _headline.text = headline;
        _details.text = $"{headline}\n\n{text.Details()}";
        _growth.text = text.Growth();
        _ending.text = text.Ending(_relic, _synergy);
        bool cleared = result.Report.Status == "cleared";
        _mythDecoration.SetActive(cleared);
        if (_ember != null)
        {
            // 결과 재조회에는 활성 장비가 없으므로 초심과 같은 첫 검 그림을 사용한다.
            _ember.overrideSprite = cleared ? _firstSword : null;
        }
        _farewell.text = result.Report.Status == "game_over" ? RecoveryText.Farewell(result.HighestLevel) : "";
        if (!sameRun)
        {
            ShowDetails(false);
        }
        _panel.SetActive(true);
        RefreshButtons();
    }

    private void ShowDetails(bool show)
    {
        _overview.SetActive(!show);
        // Content만 숨기면 상세 탭의 스크롤 영역이 요약 위에서 입력을 받는다.
        if (_scroll == null)
        {
            _details.gameObject.SetActive(show);
            return;
        }
        _scroll.gameObject.SetActive(show);
        if (show)
        {
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1;
        }
    }

    private void Choose(Action<string> request)
    {
        if (!isActiveAndEnabled || !_panel.activeInHierarchy)
        {
            return;
        }
        if (request == null || !_choice.TryBegin())
        {
            return;
        }
        RefreshButtons();
        string id = _choice.RunId;
        try
        {
            request(id);
        }
        catch
        {
            OnRequestFailed(id);
            throw;
        }
    }

    public void OnRequestFailed(string runId)
    {
        _choice.Failed(runId);
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        if (_retry == null || _toTitle == null)
        {
            return;
        }
        bool visible = isActiveAndEnabled && _panel.activeInHierarchy;
        bool available = visible && _choice.Available;
        _retry.interactable = available && _retryRequested != null;
        _toTitle.interactable = available && _titleRequested != null;
    }
}
