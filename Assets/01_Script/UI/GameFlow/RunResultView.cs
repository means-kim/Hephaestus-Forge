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
    [SerializeField] private GameObject _overview;
    [SerializeField] private Button _overviewTab;
    [SerializeField] private Button _detailsTab;
    [SerializeField] private RetryButton _retry;
    [SerializeField] private Button _toTitle;

    private GetRunResultUseCase _get;
    private Func<string, string> _relic;
    private Func<string, string> _synergy;
    private string _runId;

    public event Action<string> RetryRequested;
    public event Action<string> TitleRequested;

    private void Awake()
    {
        _overviewTab.onClick.AddListener(() => ShowDetails(false));
        _detailsTab.onClick.AddListener(() => ShowDetails(true));
        _retry.onClick.AddListener(() => Choose(RetryRequested));
        _toTitle.onClick.AddListener(() => Choose(TitleRequested));
    }

    public void Initialize(GetRunResultUseCase get, Func<string, string> relic, Func<string, string> synergy)
    {
        if (_get != null)
        {
            _get.Changed -= Refresh;
        }
        _get = get;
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
            _runId = null;
            _panel.SetActive(false);
            return;
        }

        _runId = result.Report.RunId;
        var text = new RunResultText(result);
        _title.text = text.Title;
        _headline.text = text.Headline;
        _details.text = text.Details();
        _growth.text = text.Growth();
        _ending.text = text.Ending(_relic, _synergy);
        _mythDecoration.SetActive(result.Report.Status == "cleared");
        _farewell.text = result.Report.Status == "game_over" ? RecoveryText.Farewell(result.HighestLevel) : "";
        ShowDetails(false);
        SetChoices(true);
        _panel.SetActive(true);
    }

    private void ShowDetails(bool show)
    {
        _overview.SetActive(!show);
        _details.gameObject.SetActive(show);
    }

    private void Choose(Action<string> request)
    {
        if (_runId == null || !_retry.interactable)
        {
            return;
        }
        if (request != null)
        {
            SetChoices(false);
            request(_runId);
        }
    }

    public void OnRequestFailed(string runId)
    {
        if (_runId == runId)
        {
            SetChoices(true);
        }
    }

    private void SetChoices(bool enabled)
    {
        _retry.interactable = enabled;
        _toTitle.interactable = enabled;
    }
}
