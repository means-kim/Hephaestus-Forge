using System;

public class RunResultManager
{
    private static readonly string[] Phases = { "birth", "ending", "credits", "result" };
    private string _acknowledged;

    public event Action Changed;
    public RunResultSummary Current { get; private set; }

    // 타이틀의 최신 check 응답에만 사용한다. 진행 중·확인 완료면 결과가 없다.
    public void Restore(RunResultDto report)
    {
        if (report == null)
        {
            _acknowledged = Current?.Report.RunId ?? _acknowledged;
            Clear();
            return;
        }

        Validate(report);
        // 로그아웃 때 닫은 회차라도 최신 조회에서 미확인 결과로 돌아오면 이어서 저장할 수 있다.
        if (_acknowledged == report.RunId)
        {
            _acknowledged = null;
        }
        Current = new RunResultSummary(report);
        Changed?.Invoke();
    }

    // 행동·연출 응답은 요청한 회차와 대조하고 이전 단계가 뒤늦게 도착하면 버린다.
    public bool Receive(string runId, RunResultDto report)
    {
        if (report == null || runId != report.RunId)
        {
            return false;
        }
        if (runId == _acknowledged)
        {
            return false;
        }
        var previous = Current?.Report;
        if (previous != null)
        {
            if (previous.RunId != runId || previous.Status != report.Status)
            {
                return false;
            }
            if (Array.IndexOf(Phases, report.EndingPhase) <= Array.IndexOf(Phases, previous.EndingPhase))
            {
                return false;
            }
        }

        Restore(report);
        return true;
    }

    // confirmed 성공 또는 새 회차 생성 성공 때만 호출한다. 화면을 닫는 것만으로 지우지 않는다.
    public void Acknowledge(string runId)
    {
        if (Current?.Report.RunId == runId && Current?.CanChoose == true)
        {
            _acknowledged = runId;
            Clear();
        }
    }

    private void Clear()
    {
        if (Current != null)
        {
            Current = null;
            Changed?.Invoke();
        }
    }

    private static void Validate(RunResultDto report)
    {
        if (string.IsNullOrEmpty(report.RunId) || Array.IndexOf(Phases, report.EndingPhase) < 0)
        {
            throw new ArgumentException("회차 키나 결과 단계가 잘못되었습니다.");
        }
        if (report.Status != "cleared")
        {
            bool ended = report.Status == "game_over" || report.Status == "abandoned";
            if (!ended || report.EndingPhase != "result")
            {
                throw new ArgumentException("종료 사유와 결과 단계가 일치하지 않습니다.");
            }
        }
        if (report.Statistics == null || report.ElapsedMs < 0)
        {
            throw new ArgumentException("회차 통계 또는 플레이 시간이 잘못되었습니다.");
        }
        if (report.InitialGrowth == null || report.FinalState?.CodexGrowth == null)
        {
            throw new ArgumentException("회차 시작 또는 종료 시점의 성장 값이 없습니다.");
        }
    }
}
