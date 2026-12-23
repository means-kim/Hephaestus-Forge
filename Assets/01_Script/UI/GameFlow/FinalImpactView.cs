using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

// HammerView와 강화 효과음은 기존 타격 이벤트를 쓴다. 이 화면은 반동과 방어만 더한다.
public sealed class FinalImpactView : MonoBehaviour
{
    [SerializeField] private GameObject _overlay;
    [SerializeField] private RectTransform _frame;
    [SerializeField] private CanvasGroup _flash;
    [SerializeField] private CanvasGroup _shock;
    [SerializeField] private CanvasGroup _silhouette;
    [SerializeField] private CanvasGroup _crack;
    [SerializeField] private CanvasGroup _shield;
    [SerializeField] private TMP_Text _caption;
    [SerializeField] private GameObject _r11;
    [SerializeField] private GameObject _r18;
    [SerializeField] private AudioSource _rumble;

    private PlayEnhanceEffectUseCase _effects;
    private LeaveRunUseCase _leave;
    private RequestStatusManager _requests;
    private BuffUseCase _buffs;
    private FinalImpactSequence _sequence;
    private EnhancePresentationPlan _last;
    private UniTaskCompletionSource<bool> _strike;
    private UniTaskCompletionSource _finished;
    private IDisposable _input;
    private IDisposable _timer;
    private Vector2 _origin;
    private Vector3 _scale;
    private bool _paused;
    private bool _focused = true;
    private bool _hidden;
    private bool _skipBlessing;

    public bool IsPlaying => _sequence != null;
    public event Action Finished;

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
        _leave.Left += Cancel;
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

        _last = plan;
        _sequence = new FinalImpactSequence(plan);
        _strike = new UniTaskCompletionSource<bool>();
        _finished = new UniTaskCompletionSource();
        _origin = _frame.anchoredPosition;
        _scale = _shock.transform.localScale;
        _input = _requests.LockInput();
        _timer = _buffs.PauseTimer();
        _caption.text = "파괴 방어  ·  +99 유지";
        _hidden = false;
        _skipBlessing = false;
        Draw();
        if (_rumble != null)
        {
            _rumble.Play();
        }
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
            _frame.anchoredPosition = _origin;
            _overlay.SetActive(false);
            if (_rumble != null)
            {
                _rumble.Pause();
            }
            return;
        }
        Draw();
        if (_rumble != null)
        {
            _rumble.UnPause();
        }
    }

    private void LateUpdate()
    {
        var current = _sequence;
        if (current == null || _hidden)
        {
            return;
        }
        current.Advance(Time.unscaledDeltaTime, Application.isFocused);
        Draw();
        if (!current.Striking && _strike != null)
        {
            var strike = _strike;
            _strike = null;
            if (_rumble != null)
            {
                _rumble.Stop();
            }
            strike.TrySetResult(true);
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

    private void Draw()
    {
        float age = _sequence.Age;
        float impact = Mathf.InverseLerp(0.14f, 0.74f, age);
        float kick = age < 0.14f ? 0 : (1 - impact) * (1 - impact);
        _frame.anchoredPosition = _origin + new Vector2(Mathf.Sin(age * 93) * 7, -Mathf.Cos(age * 72) * 12) * kick;
        _flash.alpha = kick * kick;
        _shock.alpha = Mathf.Sin(impact * Mathf.PI);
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
        _frame.anchoredPosition = _origin;
        _shock.transform.localScale = _scale;
        _overlay.SetActive(false);
        if (_rumble != null)
        {
            _rumble.Stop();
        }
        _timer.Dispose();
        _input.Dispose();
        try
        {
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
            _leave.Left -= Cancel;
        }
        Cancel();
    }
}
