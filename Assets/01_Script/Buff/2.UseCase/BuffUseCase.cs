using System;
using System.Collections.Generic;

// 버프 목록과 B02의 시간을 화면에 넘긴다.
public class BuffUseCase
{
    private readonly BuffManager _buffManager;

    public BuffUseCase(BuffManager buffManager)
    {
        _buffManager = buffManager;
        _buffManager.Changed += () => Changed?.Invoke();
    }

    public event Action Changed;

    public event Action<IReadOnlyList<BuffEventDto>> Released
    {
        add => _buffManager.Released += value;
        remove => _buffManager.Released -= value;
    }

    public IReadOnlyList<BuffStateDto> Buffs => _buffManager.Buffs;

    public double RemainingMs => _buffManager.RemainingMs;

    public bool IsTimerPaused => _buffManager.IsTimerPaused;

    public int PresentationSession => _buffManager.Presentation.Session;

    public void ReadPresentation(ref bool normal, ref bool special)
    {
        var history = _buffManager.Presentation;
        if (history.Session != 0)
        {
            normal = history.Normal;
            special = history.Special;
        }
    }

    public void CompletePresentation(int session, bool special)
    {
        _buffManager.Presentation.Complete(session, special);
    }

    public IDisposable PauseTimer()
    {
        return _buffManager.PauseTimer();
    }

    public void RefreshTimer()
    {
        _buffManager.RefreshTimer();
    }
}
