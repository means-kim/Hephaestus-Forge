using System.Collections.Generic;
using Cysharp.Threading.Tasks;

public class GetSynergyCandidatesUseCase
{
    private readonly SynergyManager _manager;

    public GetSynergyCandidatesUseCase(SynergyManager manager)
    {
        _manager = manager;
    }

    public UniTask<Dictionary<string, string[]>> ExecuteAsync(IEnumerable<string> offers)
    {
        return UniTask.FromResult(_manager.Candidates(offers));
    }
}
