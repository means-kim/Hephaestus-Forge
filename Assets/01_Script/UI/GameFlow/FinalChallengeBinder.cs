using System;
using UnityEngine;

public sealed class FinalChallengeBinder : MonoBehaviour
{
    [SerializeField] private FinalChallengeView _view;
    [SerializeField] private HoldButtonView _hold;
    [SerializeField] private ForgeMusicBinder _music;

    private GetEnhanceDisplayUseCase _display;
    private LeaveRunUseCase _leave;
    private RecordFinalChargeUseCase _charge;
    private Func<bool> _alreadySeen;
    private Action _recordSeen;
    private bool _active;
    private bool _submitted;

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
        _leave.Left += Stop;
        _view.EntryFinished += _recordSeen;
        Refresh();
    }

    private void Refresh()
    {
        var display = _display.Execute();
        if (display.State == EnhanceState.TargetReached && display.Preview != null)
        {
            if (!_active)
            {
                _active = true;
                _submitted = false;
                _music.EnterChallenge();
                _view.Enter(_alreadySeen());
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
            _music.ReturnToForge();
        }
    }

    public void CancelHold()
    {
        if (!_active || _submitted)
        {
            return;
        }
        _hold.CancelHold();
        _view.CancelHold();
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
            CancelHold();
            _view.Leave();
            _active = false;
        }
    }

    public void Stop()
    {
        Leave();
        _submitted = false;
        _music.Stop();
    }

    private void OnDestroy() => Disconnect();

    private void Disconnect()
    {
        if (_display == null)
        {
            return;
        }
        _display.Changed -= Refresh;
        _leave.Left -= Stop;
        _view.EntryFinished -= _recordSeen;
    }
}
