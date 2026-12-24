using System.Collections.Generic;
using UnityEngine;

// HUD를 제외한 전용 래퍼 하나만 움직인다. 기존 강화 입력과 전역 시간은 건드리지 않는다.
public sealed class GameFeelView : MonoBehaviour
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private readonly GameFeelLayer _focusLines = new();

    [SerializeField] private RectTransform _frame;
    [SerializeField] private CanvasGroup _flash;
    [SerializeField] private Animator _hit;
    [SerializeField] private GameFeelParticleView _particles;
    [SerializeField] private GameFeelAudioView _audio;

    [SerializeField] private AudioClip _record;

    private const float NormalDuration = 0.32f;
    private readonly Queue<double> _recordDue = new();
    private double _recordTime;
    private bool _finishClearSound;
    private AudioSource _recordSource;
    private GameFeelUseCase _feel;
    private GameFeelPlan _plan;
    private Vector2 _position;
    private Vector3 _scale;
    private float _alpha;
    private float _speed;
    private bool _poseApplied;
    private bool _hitStopped;
    private bool _suspended;
    private bool _frameHidden;
    private bool _chained;
    private float _age;
    private FinalImpactClock _finalClock;
    private int _strikeFrame;
    private bool _sounded;
    private bool _burst;
    private bool _paused;
    private bool _focused = true;
    private bool Hidden => _paused || !_focused;
    private bool _connected;

    public void Initialize(GameFeelUseCase feel)
    {
        if (_feel == feel)
        {
            return;
        }
        Disconnect();
        _feel = feel;
        if (isActiveAndEnabled)
        {
            Connect();
        }
    }

    private void OnEnable() => Connect();

    private void Connect()
    {
        if (_connected || _feel == null)
        {
            return;
        }
        _connected = true;
        _feel.Requested += Play;
        _feel.Cancelled += ResetEffects;
    }

    private void Play(GameFeelPlan plan)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }
        if (plan.ShakePixels == 0 && !plan.Flash)
        {
            return;
        }
        // FinalImpactView처럼 공개 전에는 다른 요청 ID의 최종 응답도 시계를 다시 시작하지 않는다.
        if (_finalClock != null)
        {
            return;
        }
        bool chained = _plan != null && plan.Focus != GameFeelFocus.Final;
        RestoreFrame();
        _finishClearSound = false;
        _plan = plan;
        _chained = chained;
        if (plan.Focus == GameFeelFocus.Final)
        {
            // 첫 1초에는 직전 일반 타격에서 이미 시작한 잔향과 입자도 남기지 않는다.
            ClearPresentation();
            _finalClock = new FinalImpactClock();
            _strikeFrame = Time.frameCount;
            if (Hidden || !Application.isFocused)
            {
                _finalClock.Suspend();
            }
        }
        else if (_record != null && plan.Input.Has(GameFeelEvent.Record))
        {
            // 다음 타격이 화면을 교체해도 이전 기록음은 원래 타격의 종료 시점에 낸다.
            _recordDue.Enqueue(_recordTime + NormalDuration);
        }
        // 가려진 동안 늦게 도착한 일반 타격은 복귀 화면에 예약하지 않는다.
        if ((Hidden || _frameHidden) && _finalClock == null)
        {
            RestoreFrame();
            return;
        }
        _age = 0;
        _burst = false;
        _sounded = false;
    }

    private void CapturePose()
    {
        // 이탈 중 다른 화면이 변경한 배치를 복귀 후의 기준으로 삼는다.
        if (_poseApplied)
        {
            return;
        }
        _poseApplied = true;
        if (_frame != null)
        {
            _position = _frame.anchoredPosition;
            _scale = _frame.localScale;
        }
        _alpha = _flash == null ? 0 : _flash.alpha;
    }

    private void SetHitStop(bool stop)
    {
        if (stop == _hitStopped)
        {
            return;
        }
        _hitStopped = stop;
        if (_hit == null)
        {
            return;
        }
        if (stop)
        {
            _speed = _hit.speed;
            _hit.speed = 0;
        }
        else if (_hit.speed == 0)
        {
            _hit.speed = _speed;
        }
    }

    private void OnApplicationPause(bool paused)
    {
        _paused = paused;
        if (paused)
        {
            SuspendStrike();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        _frameHidden = false;
        if (!focused)
        {
            SuspendStrike();
        }
    }

    private void SuspendStrike()
    {
        _finalClock?.Suspend();
        if (_suspended)
        {
            return;
        }
        _suspended = true;
        // 본편이나 게임 오버로 넘어가 자세가 끝난 뒤에도 소리와 입자는 남아 있을 수 있다.
        _finishClearSound = false;
        ClearPresentation();
        // 앞 타격을 교체한 연타의 잔여 흔들림과 섬광은 새 화면에 이어 그리지 않는다.
        if (_chained)
        {
            RestoreFrame();
        }
        else
        {
            RestorePose();
        }
    }

    private void Update() => AdvanceFrame(Time.frameCount, Time.unscaledDeltaTime, Application.isFocused);

    private void AdvanceFrame(int frame, float delta, bool focused)
    {
        // 응답이 Update 뒤에 도착해도 FinalImpactView와 같은 다음 프레임부터 센다.
        if (_finalClock != null && _strikeFrame == frame)
        {
            return;
        }
        Advance(delta, focused);
    }

    private void Advance(float delta, bool focused)
    {
        _frameHidden = !focused;
        if (Hidden)
        {
            return;
        }
        if (!focused)
        {
            SuspendStrike();
            return;
        }
        float step = _suspended ? 0 : Mathf.Clamp(delta, 0, 0.1f);
        _suspended = false;
        // 결과 공개 전에는 앞선 일반 타격의 기록음도 섞지 않는다.
        if (_finalClock == null && _recordDue.Count > 0)
        {
            _recordTime += step;
            while (_recordDue.Count > 0 && _recordDue.Peek() <= _recordTime)
            {
                _recordDue.Dequeue();
                PlayRecord();
            }
        }
        if (_plan == null)
        {
            return;
        }
        CapturePose();
        bool final = _finalClock != null;
        if (final)
        {
            _finalClock.Advance(delta, true);
            _age = _finalClock.Age;
        }
        else
        {
            _age += step;
        }
        float contact = final ? 0.9f : 0.14f;
        float elapsed = _age - contact;
        if (_plan.Focus is GameFeelFocus.GreatSuccess or GameFeelFocus.Final)
        {
            _focusLines.Show(_gameFeelArt, "FX20", _frame, elapsed, new Vector2(0.5f, 0.5f),
                Vector2.one, 1 - Mathf.InverseLerp(0, final ? 0.1f : 0.18f, elapsed));
        }
        if (!_sounded && _age >= (final ? contact : 0.08f))
        {
            _sounded = true;
            if (_audio != null)
            {
                _audio.Play(_plan.SoundKey);
            }
        }
        bool contactFrame = !_burst && elapsed >= 0;
        if (contactFrame)
        {
            _burst = true;
            if (_particles != null)
            {
                _particles.Emit(false);
            }
        }
        float stopStart = final ? 0.8f : contact;
        float stopEnd = final ? contact : contact + 0.045f;
        SetHitStop(_age >= stopStart && _age < stopEnd);
        if (_frame != null)
        {
            float zoom = final
                ? Mathf.InverseLerp(0.15f, 0.35f, _age) * (1 - Mathf.InverseLerp(0.9f, 1, _age))
                : Mathf.Sin(Mathf.Clamp01(elapsed / 0.18f) * Mathf.PI);
            _frame.localScale = _scale * (1 + (_plan.Zoom ? zoom * 0.055f : 0));
            float unit = _frame.rect.height / 360f;
            _frame.anchoredPosition = _position + ShakeOffset(elapsed, contactFrame, unit);
        }
        if (_flash != null && _plan.Flash)
        {
            float pulse = elapsed < 0 ? 0 : 1 - Mathf.Clamp01(elapsed / 0.1f);
            _flash.alpha = Mathf.Lerp(_alpha, 1, pulse);
        }
        if (_age >= (final ? FinalImpactClock.StrikeSeconds : NormalDuration))
        {
            // 최종 타격음은 기록 갱신 여부와 무관하게 초심 전환까지 이어진다.
            _finishClearSound = final && _plan.Input.Has(GameFeelEvent.Birth);
            if (final && _plan.Input.Has(GameFeelEvent.Record))
            {
                PlayRecord();
            }
            RestoreFrame();
        }
    }

    private Vector2 ShakeOffset(float elapsed, bool contactFrame, float unit)
    {
        if (elapsed < 0 || elapsed >= _plan.ShakeSeconds)
        {
            return Vector2.zero;
        }
        float progress = elapsed / _plan.ShakeSeconds;
        if (_plan.Recoil)
        {
            // 첫 접촉 프레임이 파형의 영점에 걸려도 약한 타격이 사라지지 않게 한다.
            float kick = contactFrame ? 1 : Mathf.Cos(progress * Mathf.PI * 2) * (1 - progress);
            float sign = _plan.Input.Result == GameFeelResult.Success ? 1 : -1;
            return Vector2.up * (sign * unit * _plan.ShakePixels * kick);
        }
        var direction = new Vector2(Mathf.Sin(elapsed * 97) * 0.25f, -Mathf.Cos(elapsed * 145));
        return direction * (unit * _plan.ShakePixels * (1 - progress));
    }

    private void PlayRecord()
    {
        if (_record == null)
        {
            return;
        }
        if (_recordSource == null)
        {
            _recordSource = gameObject.AddComponent<AudioSource>();
            _recordSource.playOnAwake = false;
        }
        AudioChannelView.Match(_recordSource);
        _recordSource.PlayOneShot(_record);
    }

    private void RestoreFrame()
    {
        if (_plan == null)
        {
            return;
        }
        RestorePose();
        _plan = null;
        _chained = false;
        _finalClock = null;
    }

    private void RestorePose()
    {
        if (!_poseApplied)
        {
            return;
        }
        _poseApplied = false;
        SetHitStop(false);
        _focusLines.Hide();
        if (_frame != null)
        {
            _frame.anchoredPosition = _position;
            _frame.localScale = _scale;
        }
        if (_flash != null && _plan.Flash)
        {
            _flash.alpha = _alpha;
        }
    }

    private bool KeepClearAudio()
    {
        bool clearing = _finishClearSound && _connected;
        return clearing && !_feel.HasActiveRun;
    }

    private void ResetEffects()
    {
        RestoreFrame();
        _frameHidden = false;
        _recordDue.Clear();
        _recordTime = 0;
        // +100 직후의 회차 종료에서만 SE29 잔향과 SE25를 함께 보존한다.
        ClearPresentation(KeepClearAudio());
        _finishClearSound = false;
    }

    private void ClearPresentation(bool keepAudio = false)
    {
        if (!keepAudio && _recordSource != null)
        {
            _recordSource.Stop();
        }
        if (!keepAudio && _audio != null)
        {
            _audio.Clear();
        }
        if (_particles != null)
        {
            _particles.Clear();
        }
    }

    private void OnDisable() => Disconnect();

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (!_connected)
        {
            return;
        }
        // 먼저 구독을 해제한다. 비활성화 뒤 파괴될 때 새 회차를 다시 취소하지 않는다.
        _connected = false;
        _feel.Requested -= Play;
        _feel.Cancelled -= ResetEffects;
        ResetEffects();
        _feel.Cancel();
    }
}
