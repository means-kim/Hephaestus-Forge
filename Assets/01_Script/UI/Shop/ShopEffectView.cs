using System;
using System.Text.Json;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

public class ShopEffectView : MonoBehaviour
{
    [SerializeField] private Animator _animator;
    private readonly ShopPurchasePlayback _purchases = new();

    public Func<ShopResponseDto, UniTask> Acquire { get; set; }
    public Func<SynergyChangeDto, UniTask> CompleteSynergy { get; set; }
    public Func<JsonElement, UniTask> CompleteCodex { get; set; }

    public async UniTask RefreshAsync(ShopConfigDto config, ShopResponseDto result)
    {
        _animator.SetTrigger(ShopRefreshSummary.Trigger(result));
        await UniTask.Delay(TimeSpan.FromSeconds(ShopRefreshSummary.Duration(config, result)),
            ignoreTimeScale: true, cancellationToken: destroyCancellationToken);
    }

    public UniTask PurchaseAsync(ShopResponseDto result)
    {
        return _purchases.PlayAsync(result, StartAcquisition, CompleteSynergy, CompleteCodex, destroyCancellationToken);
    }

    private UniTask StartAcquisition(ShopResponseDto result)
    {
        _animator.SetTrigger("Purchased");
        return Acquire?.Invoke(result) ?? UniTask.CompletedTask;
    }

    public void CancelPurchase() => _purchases.Cancel();

    private void OnDisable() => CancelPurchase();

    public static async UniTask PlayPurchaseAsync(ShopResponseDto result, Func<ShopResponseDto, UniTask> acquire,
        Func<SynergyChangeDto, UniTask> synergy, Func<JsonElement, UniTask> codex, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (acquire != null)
        {
            await acquire(result);
        }

        token.ThrowIfCancellationRequested();
        if (synergy != null && result.Synergy?.Activated?.Length > 0)
        {
            await synergy(result.Synergy);
        }

        token.ThrowIfCancellationRequested();
        if (codex != null && result.CodexEvents.ValueKind == JsonValueKind.Array)
        {
            if (result.CodexEvents.GetArrayLength() > 0)
            {
                await codex(result.CodexEvents);
            }
        }
    }
}
