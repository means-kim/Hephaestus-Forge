// 행동의 응답에 실려 온 회차 결과를 보관했다가, 연출이 끝나 회차에서 나올 때 결과 화면에 넘긴다.
public class RunEndManager
{
    private readonly RunResultManager _runResultManager;
    private string _runId;
    private RunResultDto _report;

    public RunEndManager(GameRequestManager gameRequestManager, RunManager runManager, RunResultManager runResultManager)
    {
        _runResultManager = runResultManager;
        gameRequestManager.RunEnded += Keep;
        runManager.Left += Deliver;
    }

    public void Keep(string runId, RunResultDto report)
    {
        _runId = runId;
        _report = report;
    }

    private void Deliver()
    {
        if (_report != null)
        {
            _runResultManager.Receive(_runId, _report);
            _report = null;
        }
    }
}
