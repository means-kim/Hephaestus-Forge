using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TitleView : MonoBehaviour
{
    [SerializeField] private TMP_Text _logo;
    [SerializeField] private RectTransform _hammer;
    [SerializeField] private Button _start;
    [SerializeField] private Button _resume;
    [SerializeField] private Button _newGame;
    [SerializeField] private Button _exit;
    [SerializeField] private GameObject _confirmation;
    [SerializeField] private Button _confirm;
    [SerializeField] private Button _cancel;
    [SerializeField] private CanvasGroup _menu;
    [SerializeField] private RectTransform _arrow;
    // 씬에서 메뉴 아래에 두는 게임 데이터 초기화 버튼
    [SerializeField] private Button _reset;

    [SerializeField] private Image _emblem;
    [SerializeField] private GameObject _book;
    [SerializeField] private GameObject _seal;
    [SerializeField] private RectTransform _shine;
    [SerializeField] private RectTransform _backdrop;
    [SerializeField] private ParticleSystem _sparks;
    [SerializeField] private AudioSource _music;
    [SerializeField] private AudioSource _strike;

    private bool _waitingForInput;
    private Vector3 _emblemScale;
    private Vector2 _origin;
    private Quaternion _rest;
    private float _time;
    private Action _restoreExitNotice;
    private readonly MenuSelection _selection = new();
    private bool _consentOpen;
    private bool _loginOpen;
    private Button[] _rows = Array.Empty<Button>();
    private Button _analyticsSettings;

    public event Action StartRequested;
    public event Action ResumeRequested;
    public event Action ReplaceRequested;
    public event Action ExitRequested;

    private void Awake()
    {
        _waitingForInput = Application.platform == RuntimePlatform.WebGLPlayer;
        if (_music != null)
        {
            _music.playOnAwake = false;
        }
        if (_strike != null)
        {
            _strike.playOnAwake = false;
        }
        _rest = _hammer.localRotation;
        if (_emblem != null)
        {
            _emblemScale = _emblem.transform.localScale;
        }
        ApplyLogo(false);
        if (_backdrop != null)
        {
            _origin = _backdrop.anchoredPosition;
        }
        _start.onClick.AddListener(() => StartRequested?.Invoke());
        _resume.onClick.AddListener(() => ResumeRequested?.Invoke());
        _newGame.onClick.AddListener(() => ConfirmReplacement(true));
        _cancel.onClick.AddListener(CloseDialog);
        _confirm.onClick.AddListener(Replace);
        _exit.onClick.AddListener(() => RequestExit(Application.platform));
    }

    private void OnEnable()
    {
        if (!_waitingForInput)
        {
            PlayMusic();
        }
    }

    // 빌드에서는 GameInstaller가 이 화면보다 먼저 깨어나 메뉴가 잠긴 채 남는다.
    // 모든 화면이 켜진 뒤 잠금과 첫 선택을 다시 맞춘다.
    private void Start()
    {
        ConfirmReplacement(false);
        SelectFirst();
    }

    private void PlayMusic()
    {
        if (_music != null)
        {
            _music.Play();
        }
    }

    public void Show(bool hasSave, bool codexComplete)
    {
        ConfirmReplacement(false);
        _start.gameObject.SetActive(!hasSave);
        _resume.gameObject.SetActive(hasSave);
        _newGame.gameObject.SetActive(hasSave);
        Arrange(hasSave);
        ApplyLogo(codexComplete);
        UpdateSettingsNavigation();
        SelectFirst();
    }

    // 아래에서부터 쌓는다. 이어하기가 있으면 세 개가 모두 들어가게 높이와 간격을 줄인다.
    private void Arrange(bool hasSave)
    {
        var rows = hasSave ? new[] { _resume, _newGame, _exit } : new[] { _start, _exit };
        _rows = rows;
        float height = hasSave ? 82f : 120f;
        float gap = hasSave ? 8f : 12f;
        float bottom = hasSave ? 18f : 34f;
        for (int i = rows.Length - 1; i >= 0; i--)
        {
            var row = (RectTransform)rows[i].transform;
            row.sizeDelta = new Vector2(row.sizeDelta.x, height);
            row.anchoredPosition = new Vector2(0f, bottom + height / 2f);
            // 낮은 버튼은 그림의 테두리도 얇게 하고 글자를 아래 그림자 위의 밝은 면에 맞춘다.
            rows[i].GetComponent<Image>().pixelsPerUnitMultiplier = hasSave ? 0.5f : 1f / 3f;
            var label = (RectTransform)row.Find("Label");
            label.sizeDelta = new Vector2(label.sizeDelta.x, hasSave ? -28f : -20f);
            label.anchoredPosition = new Vector2(0f, hasSave ? 2f : 5f);
            bottom += height + gap;
        }

        for (int i = 0; i < rows.Length; i++)
        {
            var navigation = rows[i].navigation;
            navigation.selectOnLeft = null;
            navigation.selectOnRight = null;
            // 첫 버튼의 위쪽은 프리팹에 연결한 소리 설정이다.
            if (i > 0)
            {
                navigation.selectOnUp = rows[i - 1];
            }
            navigation.selectOnDown = i < rows.Length - 1 ? rows[i + 1] : _analyticsSettings;
            rows[i].navigation = navigation;
        }
    }

    // 게임 데이터 초기화는 로그인한 뒤에만 보인다.
    public void SetSignedIn(bool signedIn)
    {
        if (_reset != null)
        {
            _reset.gameObject.SetActive(signedIn);
        }
    }

    // 계정 패널의 설정 버튼은 타이틀 프리팹 밖에 있다.
    public void BindAnalyticsSettings(Button settings)
    {
        _analyticsSettings = settings;
        Arrange(_resume.gameObject.activeSelf);
        UpdateSettingsNavigation();
    }

    private void UpdateSettingsNavigation()
    {
        if (_analyticsSettings == null)
        {
            return;
        }
        var navigation = _analyticsSettings.navigation;
        navigation.mode = Navigation.Mode.Explicit;
        navigation.selectOnUp = _exit;
        _analyticsSettings.navigation = navigation;
        _analyticsSettings.interactable = _menu.interactable;
    }

    public void SetConsentOpen(bool open)
    {
        if (_consentOpen == open)
        {
            return;
        }
        _consentOpen = open;
        // 로그인 조회와 동의 저장은 어느 쪽이 먼저 끝날지 모른다.
        // 열 때 기존 선택을 취소하고, 닫을 때 이미 표시된 메뉴만 복원한다.
        ConfirmReplacement(false);
        if (!open)
        {
            SelectFirst();
        }
    }

    // 로그인 창이 열린 동안 뒤의 메뉴를 막고 닫으면 게임 시작을 다시 선택한다.
    public void SetLoginOpen(bool open)
    {
        _loginOpen = open;
        ConfirmReplacement(false);
        if (!open)
        {
            SelectFirst();
        }
    }

    // 메뉴를 가리던 창을 닫은 화면도 부른다. 메뉴가 막혀 있으면 아무것도 선택하지 않는다.
    public void SelectFirst()
    {
        if (_menu.interactable)
        {
            _selection.Change(transform, _resume.gameObject.activeSelf ? _resume : _start);
        }
    }

    private void LateUpdate()
    {
        _selection.Apply();
        MoveArrow();
    }

    private void MoveArrow()
    {
        var system = EventSystem.current;
        PointAt(system == null ? null : system.currentSelectedGameObject);
    }

    // 선택한 메뉴 버튼 왼쪽에만 화살표를 붙인다.
    private void PointAt(GameObject selected)
    {
        bool found = false;
        foreach (var button in _rows)
        {
            if (button.gameObject == selected)
            {
                found = true;
                var row = (RectTransform)button.transform;
                _arrow.anchoredPosition = row.anchoredPosition + Vector2.left * (row.sizeDelta.x / 2f + 52f);
            }
        }
        _arrow.gameObject.SetActive(found);
    }

    private void ApplyLogo(bool codexComplete)
    {
        Color32 tint = codexComplete ? new Color32(255, 207, 72, 255) : new Color32(255, 241, 221, 255);
        if (_emblem != null)
        {
            _emblem.color = tint;
            _emblem.enabled = _emblem.sprite != null;
        }
        if (_logo != null)
        {
            _logo.color = tint;
            _logo.enabled = _emblem == null || !_emblem.enabled;
        }
        if (_book != null)
        {
            _book.SetActive(codexComplete);
        }
        if (_seal != null)
        {
            _seal.SetActive(codexComplete);
        }
    }

    private void ConfirmReplacement(bool show)
    {
        _restoreExitNotice?.Invoke();
        _restoreExitNotice = null;
        if (_menu != null)
        {
            // 로그인 배경으로만 열린 타이틀은 키보드 제출도 받지 않는다.
            bool visible = isActiveAndEnabled && _menu.isActiveAndEnabled;
            bool ready = visible && _menu.blocksRaycasts;
            bool covered = _consentOpen || _loginOpen;
            bool blocked = covered || show;
            _menu.interactable = ready && !blocked;
            if (_analyticsSettings != null)
            {
                _analyticsSettings.interactable = _menu.interactable;
            }
        }
        if (_confirmation != null)
        {
            _confirmation.SetActive(show);
        }
        _selection.Change(transform, show ? _cancel : null);
    }

    private void CloseDialog()
    {
        bool exitNotice = _restoreExitNotice != null;
        ConfirmReplacement(false);
        if (_menu.interactable)
        {
            _selection.Change(transform, exitNotice ? _exit : _newGame);
        }
    }

    private void RequestExit(RuntimePlatform platform)
    {
        if (_confirmation.activeSelf || !_menu.interactable)
        {
            return;
        }
        if (platform != RuntimePlatform.WebGLPlayer)
        {
            ExitRequested?.Invoke();
            return;
        }

        // 기존 교체 확인 창을 안내용으로만 열고 닫을 때 원래 문구와 버튼을 복원한다.
        Transform card = _cancel.transform.parent;
        var heading = card.Find("Heading").GetComponent<TMP_Text>();
        var warning = card.Find("Warning").GetComponent<TMP_Text>();
        var label = _cancel.GetComponentInChildren<TMP_Text>(true);
        var button = (RectTransform)_cancel.transform;
        string title = heading.text;
        string message = warning.text;
        string cancel = label.text;
        Vector2 position = button.anchoredPosition;
        var navigation = _cancel.navigation;
        _restoreExitNotice = () =>
        {
            if (heading != null)
            {
                heading.text = title;
            }
            if (warning != null)
            {
                warning.text = message;
            }
            if (label != null)
            {
                label.text = cancel;
            }
            if (button != null)
            {
                button.anchoredPosition = position;
                _cancel.navigation = navigation;
            }
            if (_confirm != null)
            {
                _confirm.gameObject.SetActive(true);
            }
        };
        heading.text = "게임 종료";
        warning.text = "게임을 종료하려면 브라우저에서 이 탭을 닫아 주세요.";
        label.text = "타이틀로";
        button.anchoredPosition = new Vector2(0, position.y);
        _confirm.gameObject.SetActive(false);
        _cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        _menu.interactable = false;
        _confirmation.SetActive(true);
        _selection.Change(transform, _cancel);
    }

    private void Replace()
    {
        if (_restoreExitNotice != null)
        {
            return;
        }
        ConfirmReplacement(false);
        ReplaceRequested?.Invoke();
    }

    private static bool HasNewInput()
    {
        var pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame)
        {
            return true;
        }
        var keyboard = Keyboard.current;
        return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
    }

    private void Update()
    {
        // 브라우저의 첫 입력 전에는 배경음과 반복 타격음을 예약하지 않는다.
        if (_waitingForInput && Application.isFocused)
        {
            if (HasNewInput())
            {
                _waitingForInput = false;
                PlayMusic();
            }
        }
        float previous = _time;
        _time = (_time + Time.unscaledDeltaTime) % 2.4f;
        if (previous < 0.3f && _time >= 0.3f)
        {
            if (!_waitingForInput && _strike != null)
            {
                _strike.Play();
            }
            if (_sparks != null)
            {
                _sparks.Play();
            }
        }
        float impact = Mathf.InverseLerp(0.3f, 0.55f, _time);
        if (_backdrop != null)
        {
            _backdrop.anchoredPosition = _origin + Vector2.up * (Mathf.Sin(impact * 25) * (1 - impact) * 9);
        }
        if (_emblem != null)
        {
            _emblem.transform.localScale = _emblemScale * (1 - 0.12f * Mathf.Sin(impact * Mathf.PI));
        }
        if (_shine != null)
        {
            float sweep = Mathf.InverseLerp(0.3f, 1.3f, _time);
            _shine.anchoredPosition = Vector2.right * Mathf.Lerp(-900, 900, sweep);
        }
        // 모루에 놓인 망치가 머리를 들었다가 0.3초에 모루 윗면을 친다.
        float lift = Mathf.Sin(Mathf.Clamp01(_time / 0.3f) * Mathf.PI);
        _hammer.localRotation = _rest * Quaternion.Euler(0f, 0f, -45f * lift);
    }

    private void OnDisable()
    {
        if (_music != null)
        {
            _music.Stop();
        }
        if (_emblem != null)
        {
            _emblem.transform.localScale = _emblemScale;
        }
        if (_backdrop != null)
        {
            _backdrop.anchoredPosition = _origin;
        }
        _time = 0f;
        if (_hammer != null)
        {
            _hammer.localRotation = _rest;
        }
        if (_strike != null)
        {
            _strike.Stop();
        }
        if (_sparks != null)
        {
            _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        ConfirmReplacement(false);
    }
}
