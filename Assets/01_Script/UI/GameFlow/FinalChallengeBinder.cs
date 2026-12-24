using System;
using UnityEngine;

public sealed class FinalChallengeBinder : MonoBehaviour
{
    [SerializeField] private FinalChallengeView _view;
    [SerializeField] private HoldButtonView _hold;
    [SerializeField] private ForgeMusicBinder _music;
    [SerializeField] private FinalImpactView _impact;

    private GetEnhanceDisplayUseCase _display;
    private LeaveRunUseCase _leave;
    private RecordFinalChargeUseCase _charge;
    private Func<bool> _alreadySeen;
    private Action _recordSeen;
    private bool _active;
    private bool _submitted;
    private bool _left;
    private Guid? _equipmentId;

    public void Initialize(GetEnhanceDisplayUseCase display, LeaveRunUseCase leave,
        RecordFinalChargeUseCase charge, Func<bool> alreadySeen, Action recordSeen)
    {
        Disconnect();
        _display = display;
        _leave = leave;
        _charge = charge;
        _alreadySeen = alreadySeen;
        _recordSeen = recordSeen;
        _display.Changed += Refresh;
        _display.Restored += Resume;
        _leave.Left += Exit;
        _view.EntryFinished += _recordSeen;
        _view.Enabled += Refresh;
        if (_impact != null)
        {
            _impact.Finished += Refresh;
        }
        Refresh();
    }

    // 진행 중이던 강화 요청은 회차에서 나온 뒤에 끝난다. 남아 있는 +99로 타이틀 뒤에서 다시 진입하지 않는다.
    private void Exit()
    {
        _left = true;
        Stop();
    }

    private void Resume()
    {
        _left = false;
        Refresh();
    }

    private void Refresh()
    {
        if (_left || _view == null)
        {
            return;
        }
        // 방어 결과가 먼저 반영돼도 보호막이 사라지기 전에 +99 진입을 반복하지 않는다.
        if (_impact != null && _impact.IsPlaying)
        {
            return;
        }
        var display = _display.Execute();
        if (display.FinalEquipmentId is Guid equipmentId)
        {
            if (!_view.isActiveAndEnabled)
            {
                return;
            }
            if (_active && _equipmentId != equipmentId)
            {
                Leave();
            }
            if (!_active || !_view.IsActive)
            {
                // 방어 또는 요청 거절로 같은 장비가 돌아오면 진입 시간을 다시 부과하지 않는다.
                bool resume = _submitted && _equipmentId == equipmentId;
                _equipmentId = equipmentId;
                _active = true;
                _submitted = false;
                if (_music != null)
                {
                    _music.EnterChallenge();
                    _view.MusicDuck = () => _music.MusicDuck;
                }
                _view.Enter(_alreadySeen(), resume);
            }
            return;
        }
        if (_active && display.State == EnhanceState.Requesting)
        {
            // 판정 요청은 FinalEnhancePanel에서만 보낸다. 타격 중 대장간 음악은 계속 끈다.
            _submitted = true;
            Leave();
        }
        if (display.State == EnhanceState.Cleared)
        {
            Stop();
            return;
        }
        if (_submitted && display.State != EnhanceState.Idle)
        {
            return;
        }
        if (_active || _submitted)
        {
            Leave();
            _submitted = false;
            if (_music != null)
            {
                _music.ReturnToForge();
            }
        }
    }

    public void CancelHold()
    {
        if (!_active || _submitted)
        {
            return;
        }
        if (_hold != null)
        {
            _hold.CancelHold();
        }
        if (_view != null)
        {
            _view.CancelHold();
        }
        _charge?.Cancel();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            CancelHold();
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
        {
            CancelHold();
        }
    }

    private void Leave()
    {
        if (_active)
        {
            // 종료 시 취소 연출을 다시 그리지 않고 입력과 화면을 각각 정리한다.
            _active = false;
            if (_view != null)
            {
                _view.Leave();
            }
            if (!_submitted)
            {
                if (_hold != null)
                {
                    _hold.CancelHold();
                }
                _charge?.Cancel();
            }
        }
    }

    public void Stop()
    {
        Leave();
        _submitted = false;
        if (_music != null)
        {
            _music.Stop();
        }
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_display == null)
        {
            return;
        }
        _display.Changed -= Refresh;
        _display.Restored -= Resume;
        _leave.Left -= Exit;
        if (_view != null)
        {
            _view.EntryFinished -= _recordSeen;
            _view.Enabled -= Refresh;
        }
        if (_impact != null)
        {
            _impact.Finished -= Refresh;
        }
        _display = null;
        bool muted = _active || _submitted;
        Leave();
        if (muted && _music != null)
        {
            if (_music != null)
            {
                _music.ReturnToForge();
            }
        }
        _submitted = false;
        _left = false;
    }
}
