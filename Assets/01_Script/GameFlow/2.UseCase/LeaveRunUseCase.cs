using System;

// 회차에서 나와 타이틀로 돌아간다. 포기로 기록하지 않는다.
public class LeaveRunUseCase
{
    private readonly RunManager _runManager;

    public LeaveRunUseCase(RunManager runManager)
    {
        _runManager = runManager;
    }

    // 통신 실패나 회차 종료로 나왔을 때도 알린다.
    public event Action Left
    {
        add => _runManager.Left += value;
        remove => _runManager.Left -= value;
    }

    public void Execute()
    {
        _runManager.Leave();
    }
}
