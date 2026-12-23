using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 회차의 전체 시간과 실제 시간을 재고 5초마다 저장한다.
public class PlayTimeManager
{
    private const double SaveIntervalMs = 5000;

    private readonly PlayStateRepository _repository;
    private readonly RunManager _runManager;
    private readonly BuffManager _buffManager;
    private readonly PausableClock _clock;
    private readonly TutorialManager _tutorial;
    private readonly ShopManager _shop;
    private RunSummaryDto _run;
    private IDisposable _outsidePause;
    private IDisposable _waitPause;
    private IDisposable _awayPause;
    private IDisposable _awayBuffPause;
    private UniTaskCompletionSource _saving;
    private string _confirmedPeriodic;
    private int _generation;

    // 회차에 들어온 순간 두 시계의 누계
    private double _enteredElapsedMs;
    private double _enteredActiveMs;
    private double _lastSaveMs;

    public PlayTimeManager(
        PlayStateRepository repository, RunManager runManager, BuffManager buffManager,
        RequestStatusManager requestStatusManager, PausableClock clock, TutorialManager tutorial = null,
        ShopManager shop = null)
    {
        _tutorial = tutorial;
        _shop = shop;
        _repository = repository;
        _runManager = runManager;
        _buffManager = buffManager;
        _clock = clock;
        _outsidePause = clock.Pause();
        runManager.Entered += Enter;
        runManager.Left += Leave;
        requestStatusManager.Changed += PauseLongWait;
    }

    public PlayTimeDto Current
    {
        get
        {
            long elapsedMs = _run.ElapsedMs + (long)(_clock.RunningMs - _enteredElapsedMs);
            long activeMs = _run.ActiveMs + (long)(_buffManager.ActiveMs - _enteredActiveMs);
            return new PlayTimeDto { ElapsedMs = elapsedMs, ActiveMs = Math.Min(activeMs, elapsedMs) };
        }
    }

    public IDisposable PauseClock() => _clock.Pause();
    public IDisposable PauseBuffs() => _buffManager.PauseTimer();

    // 화면이 매 프레임 부른다. 시간이 멈춰 있으면 바뀐 것이 없으므로 보내지 않는다.
    public void SaveIfDue()
    {
        bool isDue = _clock.RunningMs - _lastSaveMs >= SaveIntervalMs;
        if (isDue && _saving == null)
        {
            SaveCurrentAsync(false, periodic: true).Forget();
        }
    }

    // 지금까지의 시간을 저장한다. 보내던 저장이 있으면 끝난 뒤에 다시 보낸다.
    public UniTask<bool> SaveAsync(bool suspend = false) => SaveCurrentAsync(suspend);

    public UniTask<bool> SaveOnTabExitAsync() => SaveCurrentAsync(false, leavingTab: true);

    private async UniTask<bool> SaveCurrentAsync(bool suspend, bool periodic = false, bool leavingTab = false)
    {
        int generation = _generation;
        var history = _buffManager.Presentation;
        int session = history.Session;
        while (_saving != null)
        {
            await _saving.Task;
            // 대기열에 들어온 시점의 로그인을 기준으로 한다. 다음 계정의 보류분을 대신 보내지 않는다.
            if (generation != _generation || session != history.Session)
            {
                return false;
            }
        }

        if (!_runManager.IsPlaying)
        {
            return false;
        }

        var saving = new UniTaskCompletionSource();
        _saving = saving;
        _lastSaveMs = _clock.RunningMs;
        try
        {
            int revision = 0;
            var state = new PlayStateDto
            {
                Presentation = history.SavableChanges(),
                Shop = _shop?.UnsavedSeen,
                PlayTime = Current,
                BuffTimer = _buffManager.TimerSample,
                Suspend = suspend,
                Tutorial = _tutorial?.Changes(out revision)
            };
            // 주기 저장이 끝난 같은 프레임에 이탈하면 직전 성공 본문만 한 번 재사용한다.
            string previous = _confirmedPeriodic;
            _confirmedPeriodic = null;
            if (leavingTab && previous != null && previous == JsonSerializer.Serialize(state))
            {
                return true;
            }

            string sent = periodic ? JsonSerializer.Serialize(state) : null;
            while (await _repository.SaveAsync(state))
            {
                if (generation != _generation || session != history.Session)
                {
                    return false;
                }
                if (state.Presentation != null)
                {
                    // 전송을 기다리며 완료한 다른 연출은 보류분에 남는다.
                    history.Confirm(session, state.Presentation);
                }
                if (state.Tutorial != null)
                {
                    _tutorial.Saved(revision);
                }
                if (state.Shop != null)
                {
                    _shop.ConfirmSeen(state.Shop);
                }
                if (!suspend && !leavingTab)
                {
                    _confirmedPeriodic = sent;
                    return true;
                }

                // 이탈 중에는 다음 주기가 없을 수 있다. 응답 대기 중 생긴 변경만 이어 보내고
                // 이미 보낸 시간 표본과 타이틀 이동 기록은 반복하지 않는다.
                var shop = _shop?.UnsavedSeen;
                var tutorial = _tutorial?.Changes(out revision);
                var presentation = history.SavableChanges();
                bool isProgressSaved = shop == null && tutorial == null;
                if (isProgressSaved && presentation == null)
                {
                    return true;
                }
                state = new PlayStateDto { Shop = shop, Tutorial = tutorial, Presentation = presentation };
            }
            return false;
        }
        finally
        {
            if (_saving == saving)
            {
                _saving = null;
                saving.TrySetResult();
            }
        }
    }

    // 탭이나 창을 떠나면 모든 시간을 멈추고 저장한다.
    public void SetAway(bool isAway)
    {
        if (isAway == (_awayPause != null))
        {
            return;
        }

        if (isAway)
        {
            _awayPause = _clock.Pause();
            _awayBuffPause = _buffManager.PauseTimer();
            SaveOnTabExitAsync().Forget();
            return;
        }

        _awayPause.Dispose();
        _awayPause = null;
        _awayBuffPause.Dispose();
        _awayBuffPause = null;
    }

    private void Enter()
    {
        _confirmedPeriodic = null;
        _run = _runManager.Run;
        _shop?.ForgetSeen();
        _enteredElapsedMs = _clock.RunningMs;
        _enteredActiveMs = _buffManager.ActiveMs;
        _lastSaveMs = _clock.RunningMs;
        _outsidePause?.Dispose();
        _outsidePause = null;
    }

    private void Leave()
    {
        _shop?.ForgetSeen();
        _outsidePause ??= _clock.Pause();
        // 같은 회차로 다시 들어와도 이전 탭 이탈·타이틀 저장을 새 접속에서 보내지 않는다.
        _generation++;
        var previous = _saving;
        _saving = null;
        previous?.TrySetResult();
    }

    // 응답 대기는 최초 1초까지만 센다. Delayed는 대기가 1초를 넘긴 순간이고, 다시 시도해도 같은 대기로 본다.
    private void PauseLongWait(RequestStatus status)
    {
        if (status == RequestStatus.Idle)
        {
            _waitPause?.Dispose();
            _waitPause = null;
            return;
        }

        if (status != RequestStatus.Waiting)
        {
            _waitPause ??= _clock.Pause();
        }
    }
}
