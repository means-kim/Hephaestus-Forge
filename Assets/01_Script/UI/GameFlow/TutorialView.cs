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
    [SerializeField] private HelpMenuView _helpMenu;

    // 안내 대상 목록에서 일시정지 버튼을 찾는 이름이다. 없으면 화면 전체를 첫 강화로 받는다.
    public const string PauseTarget = "Pause";

    // 화살표 간격 16, 흔들림 5, 화살표 높이의 절반 24를 더한 값이다.
    private const float ArrowSpace = 45;

    // 4:3에서도 보관함 바와 작은 상점을 가리지 않는 자리
    private static readonly Vector2 HelpPosition = new(-150, 130);

    private readonly Vector3[] _corners = new Vector3[4];
    private readonly FocusReturnGuard _returned = new();
    private TutorialDisplayQueue _queue = new();
    private TutorialRuleSet _rules = TutorialRuleSet.Default;
    private RequestStatusManager _requests;
    private Func<string, RectTransform> _target;
    private Func<string> _finalRates;
    private string _rates;
    private double _nextFinalRead;
    private string _help;
    private string _id;
    private Vector3 _framePosition;
    private Vector2 _frameSize;
    private Vector2 _arrowPosition;
    private float _alpha;
    private bool _highlighted;
    private (float Anchor, Vector2 Position)? _panelPlace;

    public event Action StrikeRequested;
    public event Action<string> Completed;
    public event Action Skipped;
    public event Action HelpOpened;
    // 도움말을 뺀 자동 안내 중 지금 보이는 단계다.
    public string Current => _queue.Current;
    public bool RequiresFirstStrike => _queue.Mandatory;

    private void Awake()
    {
        _firstStrike.onClick.RemoveListener(Strike);
        _next.onClick.RemoveListener(Next);
        _skip.onClick.RemoveListener(SkipAll);
        _firstStrike.onClick.AddListener(Strike);
        _next.onClick.AddListener(Next);
        _skip.onClick.AddListener(SkipAll);
    }

    private void OnDestroy()
    {
        if (_firstStrike != null)
        {
            _firstStrike.onClick.RemoveListener(Strike);
        }
        if (_next != null)
        {
            _next.onClick.RemoveListener(Next);
        }
        if (_skip != null)
        {
            _skip.onClick.RemoveListener(SkipAll);
        }
    }

    public void Initialize(RequestStatusManager requests, Func<string, RectTransform> target, Func<string> finalRates)
    {
        _requests = requests;
        _target = target;
        _finalRates = finalRates;
        if (!_firstStrike.TryGetComponent(out TutorialStrikeArea area))
        {
            area = _firstStrike.gameObject.AddComponent<TutorialStrikeArea>();
        }
        area.Initialize(() => _target(PauseTarget));
        _helpMenu.Initialize(ShowHelp);
        ResetHistory();
    }

    internal void ResetHistory()
    {
        _help = null;
        _queue = new TutorialDisplayQueue();
        Refresh();
    }

    // 회차의 안내 규칙. 이력보다 먼저 넘긴다.
    public void UseRules(TutorialRuleSet rules)
    {
        _rules = rules;
        _queue.UseRules(rules);
    }

    public void LoadHistory(IEnumerable<string> completed, bool skipped)
    {
        // 재동기화로 읽던 도움말을 닫지 않는다. 회차를 벗어날 때는 ResetHistory가 닫는다.
        _queue.Load(completed, skipped);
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

    // 도움말 버튼은 첫 주제를 열고, 이미 열려 있으면 닫는다.
    public void ToggleHelp()
    {
        if (!TryDismissHelp())
        {
            ShowHelp(_helpMenu.GetFirst(_queue.Current));
        }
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
        // 자동 안내로 이미 떠 있는 내용을 도움말로 겹쳐 열면 같은 문구를 두 번 닫아야 한다.
        if (_queue.Current == id)
        {
            _help = null;
            Refresh();
            return;
        }
        if (_help != id && TutorialCopy.Get(id).Line != null)
        {
            _help = id;
            Refresh();
            HelpOpened?.Invoke();
        }
    }

    // 열린 도움말만 닫는다. ESC가 일시정지보다 먼저 부른다.
    public bool TryDismissHelp()
    {
        if (_help == null)
        {
            return false;
        }
        _help = null;
        Refresh();
        return true;
    }

    // 지금 보이는 안내의 문구와 강조 위치를 고르는 키
    private string Key => _rules.GetPresentationKey(_id);

    private bool Available() => _requests != null && !_requests.IsInputLocked;

    private void OnApplicationFocus(bool focused)
    {
        if (focused)
        {
            _returned.Return();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused)
        {
            _returned.Return();
        }
    }

    private void Strike()
    {
        if (_returned.IsBlocking)
        {
            return;
        }
        if (Available() && RequiresFirstStrike)
        {
            StrikeRequested?.Invoke();
        }
    }

    // 안내를 닫는 일은 거래가 아니다. 도감 열람이나 타격 중의 입력 잠금과 관계없이 받는다.
    private void Next()
    {
        // 결과를 기다리는 동안 복귀하면 안내가 일시정지 창보다 위에 있다.
        if (RequiresFirstStrike || _returned.IsBlocking)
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
        if (_help != null || _returned.IsBlocking)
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
        RestoreHighlight();
        ReadFinal();
        _id = _help ?? _queue.Current;
        if (_panel == null || _frame == null)
        {
            return;
        }
        _panel.SetActive(_id != null);
        if (_panel.TryGetComponent(out Graphic background))
        {
            // 안내판에 가려진 구매 버튼 등이 눌리지 않게 한다. 첫 강화는 안내판 위를 눌러도 받는다.
            background.raycastTarget = !RequiresFirstStrike;
        }
        _firstStrike.gameObject.SetActive(RequiresFirstStrike);
        _next.gameObject.SetActive(!RequiresFirstStrike);
        _skip.gameObject.SetActive(_help == null && _queue.CanSkip);
        _frame.gameObject.SetActive(false);
        _helpMenu.Show(_help);
        if (_id == null)
        {
            return;
        }
        PlacePanel();
        var copy = TutorialCopy.Get(Key);
        _line.text = copy.Line;
        _hint.text = copy.Hint;
        ShowFinalRates();
    }

    // 이전 회차에서 남은 T14가 +0 화면에 뜨지 않게 한다. 바뀌었으면 true다.
    private bool ReadFinal()
    {
        if (!_queue.HasFinal && _help != "T14")
        {
            return false;
        }
        _rates = _finalRates();
        bool ready = !string.IsNullOrEmpty(_rates);
        if (_queue.FinalReady == ready)
        {
            return false;
        }
        _queue.SetFinalReady(ready);
        return true;
    }

    // 안내를 읽는 동안에도 유물 구매나 버프 만료로 확률이 바뀐다. 최종 강화 화면과 같은 값을 유지한다.
    private void ShowFinalRates()
    {
        if (_id != "T14")
        {
            return;
        }
        string hint = TutorialCopy.Get(Key).Hint;
        _hint.text = string.IsNullOrEmpty(_rates) ? hint : $"{hint}\n{_rates}";
    }

    // 유물 안내(T08~T10)는 상점이나 유물 창 위에 뜬다. 세로 중앙은 구매 버튼과 창 닫기 버튼 사이다.
    // 최종 강화 안내(T14)는 기본 자리에 두면 도전 버튼과 확률, 화살표를 덮으므로 그 위로 올린다.
    private void PlacePanel()
    {
        var panel = (RectTransform)_panel.transform;
        _panelPlace ??= (panel.anchorMin.y, panel.anchoredPosition);
        float x = _panelPlace.Value.Position.x;
        var (anchor, position) = Key switch
        {
            // 주제를 바꿔도 누르던 버튼이 움직이지 않게 도움말은 한자리에 둔다.
            _ when _help != null => (0.5f, HelpPosition),
            "T08" or "T09" or "T10" => (0.5f, new Vector2(x, 0f)),
            "T14" => (0.5f, new Vector2(x, 24f)),
            _ => _panelPlace.Value
        };
        panel.anchorMin = new Vector2(panel.anchorMin.x, anchor);
        panel.anchorMax = new Vector2(panel.anchorMax.x, anchor);
        panel.anchoredPosition = position;
    }

    private void OnDisable() => RestoreHighlight();

    private void RestoreHighlight()
    {
        if (!_highlighted)
        {
            return;
        }
        _highlighted = false;
        if (_frame != null)
        {
            _frame.localPosition = _framePosition;
            _frame.sizeDelta = _frameSize;
        }
        if (_arrow != null)
        {
            _arrow.anchoredPosition = _arrowPosition;
            _arrow.localScale = Vector3.one;
        }
        if (_glow != null)
        {
            _glow.alpha = _alpha;
        }
    }

    private void LateUpdate()
    {
        _returned.Tick();
        // 숨어 있는 동안에는 0.25초마다, 보이는 동안에는 매 프레임 확률을 읽는다.
        if (_id == "T14" || Time.unscaledTimeAsDouble >= _nextFinalRead)
        {
            _nextFinalRead = Time.unscaledTimeAsDouble + 0.25;
            if (ReadFinal())
            {
                Refresh();
            }
        }
        if (_id == null || _frame == null)
        {
            return;
        }
        ShowFinalRates();
        var target = _target(Key);
        bool visible = target != null && target.gameObject.activeInHierarchy;
        visible &= _glow != null && _arrow != null;
        _frame.gameObject.SetActive(visible);
        if (!visible)
        {
            RestoreHighlight();
            return;
        }
        if (!_highlighted)
        {
            _highlighted = true;
            _framePosition = _frame.localPosition;
            _frameSize = _frame.sizeDelta;
            _arrowPosition = _arrow.anchoredPosition;
            _alpha = _glow.alpha;
        }

        // 같은 Overlay 캔버스의 좌표로 바꿔 레이아웃 변경과 해상도 전환을 따라간다.
        target.GetWorldCorners(_corners);
        var parent = (RectTransform)_frame.parent;
        Vector3 min = parent.InverseTransformPoint(_corners[0]);
        Vector3 max = parent.InverseTransformPoint(_corners[2]);
        _frame.localPosition = (min + max) * 0.5f;
        _frame.sizeDelta = new Vector2(max.x - min.x + 16, max.y - min.y + 16);
        float pulse = Mathf.Sin(Time.unscaledTime * 6);
        _glow.alpha = 0.75f + (0.25f * pulse);
        PlaceArrow(16 + (5 * pulse), parent.rect.yMax - max.y - 8);
    }

    // 화면 위쪽에 붙은 유물 칸은 테두리 위에 화살표가 들어갈 자리가 없다. 아래로 옮기고 뒤집어 위를 가리킨다.
    private void PlaceArrow(float gap, float space)
    {
        bool below = space < ArrowSpace;
        _arrow.localScale = new Vector3(1, below ? -1 : 1, 1);
        _arrow.anchoredPosition = Vector2.up * (below ? -_frame.sizeDelta.y - gap : gap);
    }
}
