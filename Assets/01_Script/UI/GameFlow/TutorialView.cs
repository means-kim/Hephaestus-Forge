using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialView : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _line;
    [SerializeField] private TMP_Text _hint;
    [SerializeField] private Button _firstStrike;
    [SerializeField] private Button _next;
    [SerializeField] private Button _skip;
    [SerializeField] private RectTransform _frame;
    [SerializeField] private CanvasGroup _glow;
    [SerializeField] private RectTransform _arrow;

    private readonly Vector3[] _corners = new Vector3[4];
    private TutorialDisplayQueue _queue = new();
    private RequestStatusManager _requests;
    private Func<string, RectTransform> _target;
    private Func<string> _finalRates;
    private string _help;
    private string _id;

    public event Action StrikeRequested;
    public event Action<string> Completed;
    public event Action Skipped;
    public event Action HelpOpened;
    public bool RequiresFirstStrike => _queue.Mandatory;

    private void Awake()
    {
        _firstStrike.onClick.AddListener(Strike);
        _next.onClick.AddListener(Next);
        _skip.onClick.AddListener(SkipAll);
    }

    private void OnDestroy()
    {
        _firstStrike.onClick.RemoveListener(Strike);
        _next.onClick.RemoveListener(Next);
        _skip.onClick.RemoveListener(SkipAll);
    }

    public void Initialize(RequestStatusManager requests, Func<string, RectTransform> target, Func<string> finalRates)
    {
        _requests = requests;
        _target = target;
        _finalRates = finalRates;
        ResetHistory();
    }

    internal void ResetHistory()
    {
        _help = null;
        _queue = new TutorialDisplayQueue();
        Refresh();
    }

    public void LoadHistory(IEnumerable<string> completed, bool skipped)
    {
        _queue.Load(completed, skipped);
        _help = null;
        Refresh();
    }

    public void Enqueue(IEnumerable<string> ids)
    {
        _queue.Enqueue(ids);
        Refresh();
    }

    public void FirstSucceeded()
    {
        _queue.Close(true);
        Refresh();
    }

    public void ShowHelp(string id)
    {
        if (!_queue.HistoryLoaded)
        {
            return;
        }
        if (!Available() || RequiresFirstStrike)
        {
            return;
        }
        if (_help != id && TutorialCopy.Get(id).Line != null)
        {
            _help = id;
            Refresh();
            HelpOpened?.Invoke();
        }
    }

    private bool Available() => _requests != null && !_requests.IsInputLocked;

    private void Strike()
    {
        if (Available() && RequiresFirstStrike)
        {
            StrikeRequested?.Invoke();
        }
    }

    private void Next()
    {
        if (!Available() || RequiresFirstStrike)
        {
            return;
        }
        string done = _help == null ? _queue.Close(false) : null;
        _help = null;
        Refresh();
        if (done != null)
        {
            Completed?.Invoke(done);
        }
    }

    public void SkipAll()
    {
        if (!Available() || _help != null)
        {
            return;
        }
        if (_queue.Skip())
        {
            Refresh();
            Skipped?.Invoke();
        }
    }

    public void Refresh()
    {
        _id = _help ?? _queue.Current;
        _panel.SetActive(_id != null);
        _firstStrike.gameObject.SetActive(RequiresFirstStrike);
        _next.gameObject.SetActive(!RequiresFirstStrike);
        _skip.gameObject.SetActive(_help == null && _queue.CanSkip);
        _frame.gameObject.SetActive(false);
        if (_id == null)
        {
            return;
        }
        var copy = TutorialCopy.Get(_id);
        _line.text = copy.Line;
        _hint.text = _id == "T14" ? $"{copy.Hint}\n{_finalRates()}" : copy.Hint;
    }

    private void LateUpdate()
    {
        if (_id == null)
        {
            return;
        }
        var target = _target(_id);
        bool visible = target != null && target.gameObject.activeInHierarchy;
        _frame.gameObject.SetActive(visible);
        if (!visible)
        {
            return;
        }

        // 같은 Overlay 캔버스의 좌표로 바꿔 레이아웃 변경과 해상도 전환을 따라간다.
        target.GetWorldCorners(_corners);
        var parent = _frame.parent;
        Vector3 min = parent.InverseTransformPoint(_corners[0]);
        Vector3 max = parent.InverseTransformPoint(_corners[2]);
        _frame.localPosition = (min + max) * 0.5f;
        _frame.sizeDelta = new Vector2(max.x - min.x + 16, max.y - min.y + 16);
        float pulse = Mathf.Sin(Time.unscaledTime * 6);
        _glow.alpha = 0.75f + (0.25f * pulse);
        _arrow.anchoredPosition = Vector2.up * (16 + (5 * pulse));
    }
}
