using System;

// 강화 결과 가운데 음악과 환경음을 잠시 줄일 순간을 알린다.
public class WatchAudioDuckUseCase : IDisposable
{
    private readonly PlayEnhanceEffectUseCase _effects;

    public WatchAudioDuckUseCase(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        _effects = playEnhanceEffectUseCase;
        _effects.ResultRequested += Reveal;
    }

    public event Action<AudioDuckCause> Requested;

    public void Dispose() => _effects.ResultRequested -= Reveal;

    private void Reveal(EnhancePresentationPlan plan)
    {
        // 최종 도전은 대장간 음악을 이미 끈다.
        if (plan.Result.IsFinal)
        {
            return;
        }
        if (Find(plan) is AudioDuckCause cause)
        {
            Requested?.Invoke(cause);
        }
    }

    private static AudioDuckCause? Find(EnhancePresentationPlan plan)
    {
        if (plan.Result.IsDestroyed)
        {
            return AudioDuckCause.Destruction;
        }
        if (plan.Protection != ProtectionKind.None)
        {
            return AudioDuckCause.Protection;
        }
        return plan.ResultType switch
        {
            EnhanceResultType.GreatSuccess => AudioDuckCause.GreatSuccess,
            EnhanceResultType.GreatFailure => AudioDuckCause.GreatFailure,
            _ => null
        };
    }
}
