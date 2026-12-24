// 화면에 적용한 회차와 저장 버전. 이전 회차나 낮은 버전의 응답을 걸러낸다.
public class RunVersion
{
    public string RunId { get; private set; }

    public long? SaveVersion { get; private set; }

    // 같은 회차와 저장 버전을 다시 불러와도 이전 진입에서 보낸 요청과 구분한다.
    internal long Generation { get; private set; }

    // 새 게임이나 불러오기로 회차를 정한다.
    public void Start(string runId, long saveVersion)
    {
        Generation++;
        RunId = runId;
        SaveVersion = saveVersion;
    }

    public void Clear()
    {
        Generation++;
        RunId = null;
        SaveVersion = null;
    }

    // 요청을 보낸 회차가 지금 회차이고 버전이 더 높을 때만 적용한다. 아직 저장이 없으면 첫 버전을 받는다.
    public bool TryAdvance(string requestRunId, long? saveVersion)
    {
        if (requestRunId != RunId || saveVersion <= SaveVersion)
        {
            return false;
        }

        SaveVersion = saveVersion;
        return true;
    }
}
