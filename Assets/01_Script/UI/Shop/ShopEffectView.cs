using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class ShopEffectView : MonoBehaviour
{
    [SerializeField] private Animator _animator;

    public Func<ShopResponseDto, UniTask> Acquire { get; set; }
    public Func<SynergyChangeDto, UniTask> CompleteSynergy { get; set; }
    public Func<JsonElement, UniTask> CompleteCodex { get; set; }

    public async UniTask RefreshAsync(ShopConfigDto config, ShopResponseDto result)
    {
        string trigger = result.NewLegendaryCount > 0 ? "Legendary" : "Refresh";
        _animator.SetTrigger(result.IsTripleLegendary ? "TripleLegendary" : trigger);
        await UniTask.Delay(TimeSpan.FromSeconds(ShopRefreshSummary.Duration(config, result)),
            ignoreTimeScale: true, cancellationToken: destroyCancellationToken);
    }

    public async UniTask PurchaseAsync(ShopResponseDto result)
    {
        _animator.SetTrigger("Purchased");
        if (Acquire != null)
        {
            await Acquire(result);
        }

        if (CompleteSynergy != null && result.Synergy.Activated.Length > 0)
        {
            await CompleteSynergy(result.Synergy);
        }

        if (CompleteCodex != null && result.CodexEvents.ValueKind == JsonValueKind.Array)
        {
            await CompleteCodex(result.CodexEvents);
        }
    }
}
