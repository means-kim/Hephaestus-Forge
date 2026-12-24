using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

public class BuffEffectView : MonoBehaviour
{
    [Serializable]
    private class Style
    {
        public string Id;
        public Sprite Energy;
        public AudioClip Acquire;
        public AudioClip Consume;
        public AudioClip End;
    }

    [SerializeField] private BuffVisualCatalog _catalog;
    [SerializeField] private BuffBarView _bar;
    [SerializeField] private BuffDestructionView _destruction;
    [SerializeField] private BuffBurstView[] _pool;
    [SerializeField] private Style[] _styles;
    [SerializeField] private RectTransform _anvil;
    [SerializeField] private RectTransform _shakeWrapper;
    [SerializeField] private AudioSource _sound;
    [SerializeField] private Button _skip;

    private readonly List<BuffEventDto> _awards = new();
    private readonly Dictionary<RectTransform, Vector3> _bounces = new();
    private BuffUseCase _buffs;
    private RequestStatusManager _requests;
    private BuffEffectPlan _plan;
    private IDisposable _pause;
    private IDisposable _lock;
    private UniTaskCompletionSource _finished;
    private int _spawned;
    private float _time;
    private float _bounce;
    private float _shake;
    private Vector2 _rest;
    private bool _skipPending;
    private bool _skipped;
    private bool _debrisOnly;
    private int _session;
    private Guid? _expiredId;

    private readonly BuffEffectClock _clock = new();
    private BuffPlaybackLayer _layer;
    private BuffInputShield _shield;

    public event Action<bool> Watched;
    public event Action SpecialSkipped;

    public bool IsPlaying => _finished != null;

    private bool SyncSession()
    {
        if (_buffs == null || _session == _buffs.PresentationSession)
        {
            return false;
        }

        // 파괴 대기가 끝난 뒤에도 잔해·슬롯 반동·발동 입자가 풀에 남아 있을 수 있다.
        _session = _buffs.PresentationSession;
        CancelPlayback();
        return true;
    }

    public void Initialize(BuffUseCase buffs, RequestStatusManager requests)
    {
        if (_buffs != null && _buffs != buffs)
        {
            CancelPlayback();
        }
        StopListening();
        _buffs = buffs;
        _requests = requests;
        _buffs.Released += PlayReleased;
    }

    private void StopListening()
    {
        if (_buffs != null)
        {
            _buffs.Released -= PlayReleased;
        }
    }

    // 판매·보관·교체로 해제된 버프는 입력을 막지 않고 종료 효과만 재생한다.
    private void PlayReleased(IReadOnlyList<BuffEventDto> events)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        SyncSession();
        foreach (BuffEventDto item in events)
        {
            PlayInstant(item, events);
        }
    }

    private void Awake()
    {
        _skip.onClick.AddListener(Skip);
        _skip.gameObject.AddComponent<BuffSkipPressGuard>().Initialize(() => _clock.AcceptsInput);
        _layer = new BuffPlaybackLayer(gameObject);
        _shield = BuffInputShield.Create(transform, _skip.transform, Skip);
        _skip.gameObject.SetActive(false);
        _destruction.gameObject.SetActive(false);
        foreach (var burst in _pool)
        {
            burst.Release();
        }
    }

    private void OnDestroy()
    {
        StopListening();
        if (_skip != null)
        {
            _skip.onClick.RemoveListener(Skip);
        }
    }

    public UniTask PlayAsync(IReadOnlyList<BuffEventDto> events, bool destroyed, bool special,
        bool seenNormal, bool seenSpecial, Sprite replacement, string inheritance)
    {
        if (!isActiveAndEnabled)
        {
            return UniTask.CompletedTask;
        }
        // 계정 전환 직후 첫 Update보다 새 응답이 먼저 오면 이전 대기에 합치지 않는다.
        SyncSession();
        if (_finished != null)
        {
            // 파괴 응답을 다시 전달받아도 같은 발동과 종료음을 두 번 재생하지 않는다.
            if (!destroyed && events != null)
            {
                foreach (var item in events)
                {
                    PlayInstant(item, events);
                }
            }
            return _finished.Task;
        }
        CloseDebris();
        _awards.Clear();
        if (events != null)
        {
            foreach (var item in events)
            {
                if (destroyed && item.Type == "acquire")
                {
                    BuffEffectPlan.AddAward(_awards, item);
                }
                else
                {
                    PlayInstant(item, events);
                }
            }
        }
        if (!destroyed)
        {
            return UniTask.CompletedTask;
        }
        _buffs.ReadPresentation(ref seenNormal, ref seenSpecial);
        _plan = new BuffEffectPlan(_awards.Count, destroyed, special, seenNormal, seenSpecial,
            hasInheritance: inheritance != null);
        _lock = _requests.LockInput();
        _pause = _buffs.PauseTimer();
        _finished = new UniTaskCompletionSource();
        SetPlaying(true);
        if (_plan.Special)
        {
            _bar.OrderBySlot(_awards);
        }
        _bar.HoldArrivals(_awards);
        _spawned = 0;
        _time = 0;
        _skipPending = false;
        _skipped = false;
        _skip.gameObject.SetActive(_plan.CanSkipAt(0));
        _destruction.Begin(replacement, inheritance);
        _destruction.Draw(_plan, 0);
        return _finished.Task;
    }

    // 재생하는 동안만 뒤쪽 버튼을 막고 대기 창보다 앞에 그린다.
    private void SetPlaying(bool playing)
    {
        _layer?.SetPlaying(playing);
        if (_shield != null)
        {
            _shield.gameObject.SetActive(playing);
        }
    }

    private void PlayInstant(BuffEventDto item, IReadOnlyList<BuffEventDto> events)
    {
        if (item.Type != "consume" && item.Type != "end")
        {
            return;
        }
        if (IsAlreadyExpired(item))
        {
            return;
        }
        var slot = _bar.EffectTarget(item);
        bool trigger = item.Type == "consume";
        float delay = trigger ? 0 : BuffEffectPlan.EndDelay(item, events);
        Spawn(item, slot.position, trigger ? _anvil.position : slot.position, delay);
        if (trigger && item.BuffId == "B06")
        {
            if (_shake <= 0)
            {
                _rest = _shakeWrapper.anchoredPosition;
            }
            _shake = 0.24f;
        }
    }

    // 화면에서 이미 끝낸 B02의 종료를 다음 강화 응답이 다시 알려도 반복하지 않는다.
    private bool IsAlreadyExpired(BuffEventDto item)
    {
        return item.Type == "end" && _expiredId.HasValue && item.InstanceId == _expiredId;
    }

    private void PlayTimerEnd(BuffEventDto item)
    {
        PlayInstant(item, Array.Empty<BuffEventDto>());
        _expiredId = item.InstanceId;
    }

    private void ShowArrivals()
    {
        if (_bar != null)
        {
            _bar.HoldArrivals(null);
        }
    }

    private void Spawn(BuffEventDto item, Vector3 from, Vector3 to, float delay)
    {
        Style style = null;
        foreach (Style entry in _styles)
        {
            if (entry.Id == item.BuffId)
            {
                style = entry;
                break;
            }
        }
        AudioClip clip = item.Type switch
        {
            "acquire" => _plan.PlayIndividualAwardSound ? style?.Acquire : null,
            "consume" => style?.Consume,
            _ => style?.End
        };
        var burst = Array.Find(_pool, entry => !entry.Busy);
        if (burst == null && item.Type == "acquire")
        {
            burst = Array.Find(_pool, entry => !entry.Acquisition);
        }
        if (burst != null)
        {
            burst.Begin(item, _catalog, style?.Energy, Tint(item.BuffId), from, to, delay, _sound, clip);
        }
    }

    private static Color Tint(string id) => id switch
    {
        "B01" => new Color32(255, 214, 90, 255),
        "B02" => new Color32(82, 191, 255, 255),
        "B03" => new Color32(255, 242, 194, 255),
        "B04" => new Color32(183, 122, 255, 255),
        "B05" => new Color32(255, 245, 170, 255),
        "B06" => new Color32(255, 152, 69, 255),
        "B07" => new Color32(255, 73, 61, 255),
        "B08" => new Color32(141, 215, 255, 255),
        _ => Color.white
    };

    private void OnApplicationFocus(bool focused)
    {
        _clock.SetFocus(focused);
        if (!focused)
        {
            _layer?.Leave();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        _clock.SetPaused(paused);
        if (paused)
        {
            _layer?.Leave();
        }
    }

    private void OnEnable()
    {
        _clock.SetFocus(Application.isFocused);
        if (_bar != null)
        {
            _bar.TimerEnded += PlayTimerEnd;
        }
    }

    private void Update()
    {
        if (SyncSession() || !_clock.CanAdvance())
        {
            return;
        }
        _layer?.RestoreOrder();
        if (_requests?.IsInputLocked == false)
        {
            _layer?.Settle();
        }
        float delta = BuffEffectClock.Limit(Time.unscaledDeltaTime);
        UpdateReaction(delta);
        if (_debrisOnly)
        {
            _time += delta;
            if (_time >= _plan.VisualEnd)
            {
                CloseDebris();
            }
            else
            {
                _destruction.Draw(_plan, _time, true, true);
            }
        }
        foreach (var burst in _pool)
        {
            burst.Tick(delta);
        }
        if (_finished == null)
        {
            return;
        }
        _time += delta;
        if (_destruction.gameObject.activeSelf)
        {
            _destruction.Draw(_plan, _time, _skipped || _skipPending);
        }
        if (_skipPending)
        {
            return;
        }
        if (_skipped)
        {
            if (_time >= _plan.Total)
            {
                Finish(false, true);
            }
            return;
        }
        if (_plan.CanSkipAt(_time))
        {
            _skip.gameObject.SetActive(true);
        }
        while (_spawned < _awards.Count && _time >= _plan.Appear(_spawned))
        {
            var item = _awards[_spawned];
            float offset = (_spawned - ((_awards.Count - 1) * 0.5f)) * 120;
            Spawn(item, _anvil.TransformPoint(offset, 150, 0), _bar.EffectTarget(item).position, 0);
            _spawned++;
        }
        float flight = Mathf.InverseLerp(_plan.Flight, _plan.Total, _time);
        foreach (var burst in _pool)
        {
            if (burst.Acquisition)
            {
                burst.Fly(delta, flight);
            }
        }
        if (_time >= _plan.Total)
        {
            Finish(true);
        }
    }

    // 최초 시청과 획득 없는 파괴도 입력을 소비해 강화로 넘어가지 않게 한다.
    public bool ConsumeEnhanceInput()
    {
        if (_finished == null)
        {
            return false;
        }
        Skip();
        return true;
    }

    public void Skip()
    {
        if (_skipped || !_clock.AcceptsInput)
        {
            return;
        }
        if (_finished != null && _plan.CanSkipAt(_time))
        {
            _skipPending = true;
        }
    }

    private void LateUpdate()
    {
        if (_skipPending && SyncSession())
        {
            return;
        }
        // 강화 입력의 Update가 끝날 때까지 잠금을 유지한다.
        if (_skipPending && _clock.AcceptsInput)
        {
            // 마지막 Update에서 새 검까지 공개했으면 다음 프레임으로 잠금을 넘기지 않는다.
            if (_time >= _plan.Total)
            {
                Finish(false, true);
                return;
            }

            // 새 검과 잔해는 같은 시간표에서 계속 그린다. 획득 풀만 먼저 반환한다.
            _skipped = true;
            _skipPending = false;
            _skip.gameObject.SetActive(false);
            foreach (var burst in _pool)
            {
                if (burst.Acquisition)
                {
                    burst.Release();
                }
            }
            _destruction.HideBlessing();
            ShowArrivals();
        }
    }

    private void Finish(bool completed, bool skipped = false)
    {
        var done = _finished;
        _finished = null;
        _skipPending = false;
        SetPlaying(false);
        ShowArrivals();
        _skip.gameObject.SetActive(false);
        if (_destruction.gameObject.activeSelf)
        {
            // 0~1개 획득은 잔해보다 먼저 끝난다. 잔해만 남기고 입력과 타이머를 돌려준다.
            bool finished = completed || skipped;
            _debrisOnly = finished && _time < _plan.VisualEnd;
            if (_debrisOnly)
            {
                _destruction.Draw(_plan, _time, true, true);
            }
            else
            {
                _destruction.Close(completed);
            }
        }
        foreach (var burst in _pool)
        {
            if (burst.Acquisition || (!completed && !skipped))
            {
                burst.Release();
            }
        }
        if (!completed && !skipped)
        {
            StopSound();
            ClearReaction();
        }
        else if (completed && _plan.Count > 0)
        {
            foreach (var item in _awards)
            {
                var slot = _bar.EffectTarget(item);
                _bounces.TryAdd(slot, slot.localScale);
            }
            _bounce = 0.18f;
        }
        _awards.Clear();
        _pause.Dispose();
        _lock.Dispose();
        try
        {
            if (skipped && _plan.Special)
            {
                SpecialSkipped?.Invoke();
            }
            if (completed && _plan.Count > 0)
            {
                if (_session == _buffs.PresentationSession)
                {
                    _buffs.CompletePresentation(_session, _plan.Special);
                    Watched?.Invoke(_plan.Special);
                }
            }
        }
        finally
        {
            done.TrySetResult();
        }
    }

    private void UpdateReaction(float delta)
    {
        if (_shake > 0)
        {
            _shake = Mathf.Max(0, _shake - delta);
            _shakeWrapper.anchoredPosition = _rest + (Vector2.right * (40 * _shake * Mathf.Sin(_shake * 120)));
        }
        if (_bounce > 0)
        {
            _bounce = Mathf.Max(0, _bounce - delta);
            float scale = 1 + (0.2f * Mathf.Sin(Mathf.PI * _bounce / 0.18f));
            foreach (var pair in _bounces)
            {
                pair.Key.localScale = pair.Value * scale;
            }
            if (_bounce == 0)
            {
                _bounces.Clear();
            }
        }
    }

    private void ClearReaction()
    {
        if (_shake > 0 && _shakeWrapper != null)
        {
            _shakeWrapper.anchoredPosition = _rest;
        }
        foreach (var pair in _bounces)
        {
            if (pair.Key != null)
            {
                pair.Key.localScale = pair.Value;
            }
        }
        _bounces.Clear();
        _shake = _bounce = 0;
    }

    private void StopSound()
    {
        if (_sound != null)
        {
            _sound.Stop();
        }
    }

    private void CloseDebris()
    {
        if (_debrisOnly)
        {
            _debrisOnly = false;
            _destruction.Close();
        }
    }

    private void OnDisable()
    {
        if (_bar != null)
        {
            _bar.TimerEnded -= PlayTimerEnd;
        }
        CancelPlayback();
    }

    private void CancelPlayback()
    {
        // 파괴 순서에 의존하지 않게 완료·스킵 연출과 분리한다.
        _debrisOnly = false;
        var done = _finished;
        _finished = null;
        _skipPending = false;
        SetPlaying(false);
        ShowArrivals();
        _awards.Clear();
        if (_skip != null)
        {
            _skip.gameObject.SetActive(false);
        }
        if (_destruction != null && _destruction.gameObject.activeSelf)
        {
            _destruction.Close();
        }
        else if (_destruction != null)
        {
            _destruction.StopBlessing();
        }
        ClearReaction();
        StopSound();
        foreach (var burst in _pool ?? Array.Empty<BuffBurstView>())
        {
            if (burst != null)
            {
                burst.Release();
            }
        }
        if (done != null)
        {
            _pause.Dispose();
            _lock.Dispose();
            done.TrySetResult();
        }
    }
}
