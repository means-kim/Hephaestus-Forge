using System;

public class TutorialUseCase
{
    private readonly TutorialManager _manager;
    private readonly RequestStatusManager _requests;

    public TutorialUseCase(TutorialManager manager, RequestStatusManager requests)
    {
        _manager = manager;
        _requests = requests;
    }

    public event Action Left
    {
        add => _manager.Left += value;
        remove => _manager.Left -= value;
    }

    public bool AllowsOtherInput => _manager.AllowsOtherInput && !_requests.IsInputLocked;
    public TutorialRuleSet Rules => _manager.Rules;
    public bool CanStrike => _manager.Mandatory && !_requests.IsInputLocked;

    public void Bind(Action<string[], bool> load, Action<string[]> enqueue, Action firstSucceeded)
    {
        _manager.Loaded += load;
        _manager.Queued += enqueue;
        _manager.FirstSucceeded += firstSucceeded;
    }

    public void Unbind(Action<string[], bool> load, Action<string[]> enqueue, Action firstSucceeded)
    {
        _manager.Loaded -= load;
        _manager.Queued -= enqueue;
        _manager.FirstSucceeded -= firstSucceeded;
    }

    public void Complete(string id) => _manager.Complete(id);
    public void Skip() => _manager.Skip();

    public void Enhanced(EnhanceResultDto result, bool firstConfirmed, bool destructionBuff, TutorialTrigger other)
    {
        if (firstConfirmed)
        {
            _manager.FirstConfirmed();
        }
        if (result.IsDestroyed)
        {
            other |= TutorialTrigger.Destruction;
        }
        if (destructionBuff)
        {
            other |= TutorialTrigger.DestructionBuff;
        }
        _manager.Observe(other, result.LevelAfter);
    }

    public void Purchased(ShopResponseDto result, TutorialTrigger other)
    {
        if (result.RelicId != null)
        {
            other |= TutorialTrigger.Purchase;
        }
        if (result.EtherDelta > 0)
        {
            other |= TutorialTrigger.Ether;
        }
        SynergyChanged(result.Synergy, other);
    }

    public void SynergyChanged(SynergyChangeDto change, TutorialTrigger other)
    {
        if (change?.Discovered?.Length > 0)
        {
            other |= TutorialTrigger.Discovery;
        }
        if (change?.Activated?.Length > 0)
        {
            other |= TutorialTrigger.Activation;
        }
        _manager.Observe(other, 0);
    }

    public void Notify(TutorialTrigger triggers) => _manager.Observe(triggers, 0);
}
