using System;
using Cysharp.Threading.Tasks;

public class ChooseRunResultUseCase
{
    private readonly RunResultChoiceManager _choices;

    public ChooseRunResultUseCase(RunResultChoiceManager choices)
    {
        _choices = choices;
    }

    public event Action<string> Failed
    {
        add => _choices.Failed += value;
        remove => _choices.Failed -= value;
    }

    public event Action ReturnedToTitle
    {
        add => _choices.ReturnedToTitle += value;
        remove => _choices.ReturnedToTitle -= value;
    }

    public void Retry(string runId) => _choices.ChooseAsync(runId, true).Forget();
    public void Title(string runId) => _choices.ChooseAsync(runId, false).Forget();
}
