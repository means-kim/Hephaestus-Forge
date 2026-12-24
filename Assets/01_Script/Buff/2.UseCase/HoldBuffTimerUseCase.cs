using System;

// 유물 관리창처럼 직접 멈추지 않는 메뉴가 열려 있는 동안 B02와 실제 플레이 시간을 멈춘다. 화면마다 따로 만든다.
public class HoldBuffTimerUseCase
{
    private readonly BuffManager _buffManager;
    private IDisposable _pause;

    public HoldBuffTimerUseCase(BuffManager buffManager)
    {
        _buffManager = buffManager;
    }

    // 같은 상태를 여러 번 알려도 토큰은 하나만 잡는다.
    public void Set(bool isOpen)
    {
        if (isOpen)
        {
            _pause ??= _buffManager.PauseTimer();
            return;
        }

        _pause?.Dispose();
        _pause = null;
    }
}
