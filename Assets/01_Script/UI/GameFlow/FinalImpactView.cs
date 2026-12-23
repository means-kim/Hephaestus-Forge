using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// 확대·반동·SE29는 공통 재생기가 맡는다. 성공 섬광은 초심 공개에만 있다.
public sealed class FinalImpactView : MonoBehaviour
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private readonly GameFeelLayer _lightning = new();

    [SerializeField] private GameObject _overlay;
    [SerializeField] private CanvasGroup _hud;
    [SerializeField] private CanvasGroup _circle;
    [SerializeField] private RectTransform _bolts;
    [SerializeField] private RectTransform _anvil;
    [SerializeField] private RectTransform _hammer;
    [SerializeField] private CanvasGroup _flash;
    [SerializeField] private CanvasGroup _shock;
    [SerializeField] private CanvasGroup _silhouette;
    [SerializeField] private CanvasGroup _crack;
    [SerializeField] private CanvasGroup _shield;
    [SerializeField] private TMP_Text _caption;
    [SerializeField] private GameObject _r11;
    [SerializeField] private GameObject _r18;

    private PlayEnhanceEffectUseCase _effects;
    private LeaveRunUseCase _leave;
    private RequestStatusManager _requests;
    private BuffUseCase _buffs;
    private FinalImpactSequence _sequence;
    private int _strikeFrame;
    private EnhancePresentationPlan _last;
    private readonly HashSet<Guid> _attempts = new();
    private UniTaskCompletionSource<bool> _strike;
    private UniTaskCompletionSource _finished;
    private IDisposable _input;
    private IDisposable _timer;
    private float _hudAlpha;
    private Vector3 _boltScale;
    private Vector3 _anvilScale;
    private Quaternion _rest;
    private Vector3 _scale;
    private bool _paused;
    private bool _focused = true;
    private bool _hidden;
    private bool _skipBlessing;

    public bool IsPlaying => _sequence != null;
    public event Action Finished;
    public bool IsStriking => _strike != null;
    public event Action<bool> StrikeEnded;

    public void Initialize(PlayEnhanceEffectUseCase effects, LeaveRunUseCase leave,
        RequestStatusManager requests, BuffUseCase buffs)
    {
        Disconnect();
        _effects = effects;
        _leave = leave;
        _requests = requests;
        _buffs = buffs;
        _overlay.SetActive(false);
        _effects.StrikeRequested += Begin;
        _effects.BuffRequested += WaitForResultAsync;
        _leave.Left += Leave;
    }

    private void Begin(EnhancePresentationPlan plan)
    {
        if (!plan.Result.IsFinal || !isActiveAndEnabled)
        {
            return;
        }
        if (IsPlaying || plan == _last)
        {
            return;
        }

        // 같은 확정 응답을 역직렬화하면 계획 인스턴스는 달라져도 최종 도전 ID는 같다.
        if (plan.Result.AttemptId is Guid id && !_attempts.Add(id))
        {
            return;
        }
        _last = plan;
        _sequence = new FinalImpactSequence(plan);
        _strikeFrame = Time.frameCount;
        _strike = new UniTaskCompletionSource<bool>();
        _finished = new UniTaskCompletionSource();
        if (_hud != null)
        {
            _hudAlpha = _hud.alpha;
        }
        if (_bolts != null)
        {
            _boltScale = _bolts.localScale;
        }
        if (_anvil != null)
        {
            _anvilScale = _anvil.localScale;
        }
        if (_hammer != null)
        {
            _rest = _hammer.localRotation;
        }
        _scale = _shock.transform.localScale;
        _input = _requests.LockInput();
        _timer = _buffs.PauseTimer();
        _caption.text = "파괴 방어  ·  +99 유지";
        _hidden = false;
        _skipBlessing = false;
        Draw();
        RefreshVisibility();
    }

    // 같은 타격의 파괴와 계승은 공통 1초 뒤에 함께 시작하고, 도감은 전체 구간 뒤에 시작한다.
    public UniTask<bool> WaitForStrikeAsync(EnhancePresentationPlan plan)
    {
        if (!IsPlaying || _sequence.Plan != plan)
        {
            return UniTask.FromResult(false);
        }
        return _strike == null ? UniTask.FromResult(true) : _strike.Task;
    }

    public UniTask WaitForResultAsync(EnhancePresentationPlan plan) =>
        _sequence?.Plan == plan && _finished != null ? _finished.Task : UniTask.CompletedTask;

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        RefreshVisibility();
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        bool hidden = _paused || !_focused;
        if (!IsPlaying || hidden == _hidden)
        {
            return;
        }
        _hidden = hidden;
        if (hidden)
        {
            _sequence.Suspend();
            DrawStrike(1);
            _overlay.SetActive(false);
            return;
        }
        Draw();
    }

    private void LateUpdate() => AdvanceFrame(Time.frameCount, Time.unscaledDeltaTime, Application.isFocused);

    private void AdvanceFrame(int frame, float delta, bool focused)
    {
        var current = _sequence;
        if (current == null || _hidden)
        {
            return;
        }
        // Begin에서 이미 0초를 그렸다. 게임필 Update보다 먼저 한 프레임을 소비하지 않는다.
        if (_strikeFrame == frame)
        {
            return;
        }
        current.Advance(delta, focused);
        Draw();
        if (!current.Striking && _strike != null)
        {
            var strike = _strike;
            _strike = null;
            try
            {
                StrikeEnded?.Invoke(true);
            }
            finally
            {
                strike.TrySetResult(true);
            }
        }
        if (_sequence != current || current.Striking)
        {
            return;
        }
        if (current.Finished || _skipBlessing)
        {
            Close(true);
        }
    }

    public static float Descent(float age) => Mathf.InverseLerp(0.6f, 0.8f, age);

    private void DrawStrike(float age)
    {
        bool active = age < FinalImpactSequence.StrikeSeconds;
        float circle = Mathf.InverseLerp(0.15f, 0.35f, age);
        _lightning.Show(_gameFeelArt, "SS13", _overlay == null ? null : _overlay.transform,
            active ? age - 0.35f : -1, new Vector2(0.5f, 0.65f), new Vector2(0.3f, 0.7f));
        float gather = Mathf.InverseLerp(0.35f, 0.6f, age);
        if (_hud != null)
        {
            _hud.alpha = active ? _hudAlpha * (1 - Mathf.InverseLerp(0, 0.15f, age)) : _hudAlpha;
        }
        if (_circle != null)
        {
            _circle.alpha = active ? circle : 0;
        }
        if (_bolts != null)
        {
            _bolts.localScale = _boltScale * (active ? circle * (1 - gather) : 0);
        }
        if (_anvil != null)
        {
            _anvil.localScale = _anvilScale * (active ? 1 + 0.15f * gather : 1);
        }
        if (_hammer != null)
        {
            _hammer.localRotation = active ? _rest * Quaternion.Euler(0, 0, -60.5f * Descent(age)) : _rest;
        }
    }

    private void Draw()
    {
        float age = _sequence.Age;
        DrawStrike(age);
        float impact = Mathf.InverseLerp(0.9f, 1, age);
        if (_flash != null)
        {
            _flash.alpha = 0;
        }
        _shock.alpha = _sequence.Striking ? Mathf.Sin(impact * Mathf.PI) : 0;
        _shock.transform.localScale = _scale * Mathf.Lerp(0.3f, 2.5f, impact);
        _silhouette.alpha = Mathf.InverseLerp(0.2f, 0.5f, age) * (1 - Mathf.InverseLerp(0.75f, 1, age));

        float defense = age - FinalImpactSequence.StrikeSeconds;
        if (!_sequence.Defending)
        {
            defense = 0;
        }
        _crack.alpha = Mathf.InverseLerp(0, 0.2f, defense) * (1 - Mathf.InverseLerp(0.65f, 1.2f, defense));
        _shield.alpha = Mathf.InverseLerp(0.2f, 0.5f, defense) * (1 - Mathf.InverseLerp(1.2f, 1.5f, defense));
        _caption.alpha = _shield.alpha;
        string id = _sequence.Plan.Result.Protection?.RelicId;
        if (_r11 != null)
        {
            _r11.SetActive(_sequence.Defending && id == "R11");
        }
        if (_r18 != null)
        {
            _r18.SetActive(_sequence.Defending && id == "R18");
        }
        // 실제 파괴·계승·특별 축복은 기존 BuffEffectView 한 곳에서만 보여 준다.
        _overlay.SetActive(_sequence.Striking || _sequence.Defending);
    }

    // 건너뛸 수 있는지는 기존 축복 화면이 시청 기록을 확인한 뒤 결정한다.
    public void OnBlessingSkipped(EnhancePresentationPlan plan)
    {
        if (!IsPlaying || _sequence.Plan != plan)
        {
            return;
        }
        // 공통 타격은 생략하지 않는다. 같은 프레임의 다른 입력 처리가 끝난 뒤 잠금을 푼다.
        _skipBlessing = plan.Result.IsDestroyed;
    }

    private void OnDisable() => Cancel();

    private void Leave()
    {
        _attempts.Clear();
        _last = null;
        Cancel();
    }

    private void Cancel() => Close(false);

    private void Close(bool completed)
    {
        if (!IsPlaying)
        {
            return;
        }

        var strike = _strike;
        var finished = _finished;
        _sequence = null;
        _strike = null;
        _finished = null;
        DrawStrike(1);
        if (_bolts != null)
        {
            _bolts.localScale = _boltScale;
        }
        if (_shock != null)
        {
            _shock.transform.localScale = _scale;
        }
        if (_overlay != null)
        {
            _overlay.SetActive(false);
        }

        _timer.Dispose();
        _input.Dispose();
        try
        {
            if (strike != null)
            {
                StrikeEnded?.Invoke(false);
            }
            if (completed)
            {
                Finished?.Invoke();
            }
        }
        finally
        {
            strike?.TrySetResult(false);
            finished.TrySetResult();
        }
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_effects != null)
        {
            _effects.StrikeRequested -= Begin;
            _effects.BuffRequested -= WaitForResultAsync;
            _leave.Left -= Leave;
        }
        Leave();
    }
}
