using Cysharp.Threading.Tasks;

public class EndingProgressRepository
{
    private readonly GameRequestManager _requests;

    public EndingProgressRepository(GameRequestManager requests)
    {
        _requests = requests;
    }

    public virtual UniTask<RpcResponseDto<EndingProgressDto>> SaveAsync(string runId, string phase)
    {
        return _requests.EnterAsync<EndingProgressDto>(
            "update_ending_phase", null, null, new EndingPhaseRequestDto(runId, phase));
    }
}
