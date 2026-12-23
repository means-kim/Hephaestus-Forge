using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

// 서버가 확정한 일시 효과 목록을 보관하고 B02의 시간을 관리한다.
public class BuffManager
{
    private const string StateKey = "buffs";
    private const string StoredReason = "STORED";

    private readonly BuffTimer _timer;
    private List<BuffStateDto> _buffs = new();
    private IDisposable _requestPause;
    private bool _isExpiryNotified;

    public BuffManager(RequestStatusManager requestStatusManager, BuffTimer timer)
    {
        _timer = timer;
        requestStatusManager.Changed += PauseWhileRequesting;
    }

    // 목록이 바뀌거나 B02가 만료되면 알린다.
    public event Action Changed;

    // 판매·보관·교체로 장비가 떠나 끝난 귀속 버프를 알린다. 강화 응답은 강화 연출이 따로 재생한다.
    public event Action<IReadOnlyList<BuffEventDto>> Released;

    public BuffPresentationManager Presentation { get; } = new();

    // 표시 순서대로 돌려준다. 만료된 B02는 서버가 지우기 전에도 빼고, 보관 장비의 효과도 뺀다.
    public IReadOnlyList<BuffStateDto> Buffs => BuffDisplayOrder.Sort(_buffs.Where(IsShown));

    public double RemainingMs => _timer.RemainingMs;

    public bool IsTimerPaused => _timer.IsPaused;

    // 메뉴, 연출, 응답 대기를 뺀 실제 플레이 시간의 누계. 회차와 관계없이 커지므로 차이만 쓴다.
    public double ActiveMs => _timer.RunningMs;

    // B02가 끝났지만 서버가 아직 지우지 않았다.
    public bool IsTimerExpired => _timer.IsExpired;

    // 만료 뒤 서버가 목록에서 B02를 지워도 이전 미리보기의 보정은 되살리지 않는다.
    public bool HasActiveTimer => _timer.IsActive;

    // 강화 요청을 접수한 순간의 B02 경과 시간. B02가 없으면 null이다.
    public BuffTimerSampleDto TimerSample => _timer.GetSample();

    // 각 기능은 응답의 state_changes를 그대로 넘긴다. 버프가 바뀌지 않은 응답이면 무시한다.
    public void ApplyStateChanges(JsonElement stateChanges)
    {
        // 시작·이어하기 응답만 시청 이력을 포함한다. 버프 변경 알림보다 먼저 반영한다.
        if (stateChanges.TryGetProperty("presentation_state", out JsonElement history)
            && history.ValueKind == JsonValueKind.Object)
        {
            Presentation.Restore(Presentation.Session, history.Deserialize<BuffPresentationDto>());
        }

        if (!stateChanges.TryGetProperty(StateKey, out JsonElement buffs))
        {
            return;
        }

        _buffs = buffs.Deserialize<List<BuffStateDto>>();
        SyncTimer();
        _isExpiryNotified = _timer.IsExpired;
        Changed?.Invoke();
    }

    // 상태를 반영한 뒤에 부른다.
    public void NotifyReleased(BuffEventDto[] events)
    {
        if (events?.Length > 0)
        {
            Released?.Invoke(events);
        }
    }

    // 장비를 팔거나 옮기면 영향을 받는 B04, B07, SB04. 보관 장비의 SB04도 돌려준다.
    public IEnumerable<BuffStateDto> GetBoundEffects(Guid equipmentId)
    {
        return _buffs.Where(buff => buff.EquipmentInstanceId == equipmentId);
    }

    // 화면이나 연출이 B02를 멈출 때 부르고, 끝나면 받은 토큰을 Dispose한다.
    public IDisposable PauseTimer()
    {
        return _timer.Pause();
    }

    // 화면이 매 프레임 부른다. 만료된 순간에 한 번만 알린다.
    public void RefreshTimer()
    {
        if (_timer.IsExpired == _isExpiryNotified)
        {
            return;
        }

        _isExpiryNotified = _timer.IsExpired;
        Changed?.Invoke();
    }

    private static bool IsTimed(BuffStateDto buff)
    {
        return buff.DurationMs.HasValue;
    }

    private bool IsShown(BuffStateDto buff)
    {
        if (buff.Reason == StoredReason)
        {
            return false;
        }

        return !IsTimed(buff) || !_timer.IsExpired;
    }

    private void SyncTimer()
    {
        BuffStateDto timed = _buffs.FirstOrDefault(IsTimed);
        if (timed == null)
        {
            _timer.Clear();
            return;
        }

        int durationMs = timed.DurationMs.Value;
        _timer.Sync(timed.InstanceId.Value, durationMs, durationMs - timed.RemainingMs.Value);
    }

    // 강화 외의 요청을 포함해 모든 서버 응답 대기 중에는 B02를 멈춘다.
    private void PauseWhileRequesting(RequestStatus status)
    {
        if (status == RequestStatus.Idle)
        {
            _requestPause?.Dispose();
            _requestPause = null;
            return;
        }

        _requestPause ??= _timer.Pause();
    }
}
