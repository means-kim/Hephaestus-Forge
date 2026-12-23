using System;
using UnityEngine;

public class TutorialBinder : MonoBehaviour
{
    [SerializeField] private TutorialView _view;
    private TutorialUseCase _actions;
    private LeaveRunUseCase _leave;
    private Action _strike;

    public bool CanStrike => _actions?.CanStrike == true;
    public bool AllowsOtherInput => _actions?.AllowsOtherInput == true;

    public void Initialize(TutorialUseCase actions, LeaveRunUseCase leave, RequestStatusManager requests,
        Func<string, RectTransform> target, Func<string> finalRates, Action strike)
    {
        if (_actions != null)
        {
            throw new InvalidOperationException("이미 연결된 튜토리얼입니다.");
        }
        _actions = actions;
        _leave = leave;
        _strike = strike;
        _view.Initialize(requests, target, finalRates);
        _actions.Bind(_view.LoadHistory, _view.Enqueue, _view.FirstSucceeded);
        _view.StrikeRequested += Strike;
        _view.Completed += _actions.Complete;
        _view.Skipped += _actions.Skip;
        _leave.Left += _view.ResetHistory;
    }

    public void Strike()
    {
        if (CanStrike)
        {
            _strike();
        }
    }

    public bool TryDismissHelp() => _view.TryDismissHelp();

    private void OnDestroy()
    {
        if (_actions == null)
        {
            return;
        }
        _actions.Unbind(_view.LoadHistory, _view.Enqueue, _view.FirstSucceeded);
        _view.StrikeRequested -= Strike;
        _view.Completed -= _actions.Complete;
        _view.Skipped -= _actions.Skip;
        _leave.Left -= _view.ResetHistory;
    }
}
