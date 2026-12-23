// 같은 결과를 다시 그려도 처리 중인 선택은 유지한다.
public class ResultChoice
{
    public string RunId { get; private set; }
    public bool Available { get; private set; }

    public void Show(string runId)
    {
        if (RunId != runId)
        {
            RunId = runId;
            Available = runId != null;
        }
    }

    public bool TryBegin()
    {
        if (!Available)
        {
            return false;
        }
        Available = false;
        return true;
    }

    public void Failed(string runId)
    {
        if (RunId != null && RunId == runId)
        {
            Available = true;
        }
    }
}
