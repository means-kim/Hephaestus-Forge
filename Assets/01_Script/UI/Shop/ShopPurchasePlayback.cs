using System;
using System.Text.Json;
using System.Threading;
using Cysharp.Threading.Tasks;

// 한 상점의 다음 구매가 시작되면 이전 구매의 남은 연출을 취소한다.
public sealed class ShopPurchasePlayback
{
    private CancellationTokenSource _current;

    public void Cancel()
    {
        _current?.Cancel();
    }

    public async UniTask PlayAsync(ShopResponseDto result, Func<ShopResponseDto, UniTask> acquire,
        Func<SynergyChangeDto, UniTask> synergy, Func<JsonElement, UniTask> codex, CancellationToken lifetime = default)
    {
        lifetime.ThrowIfCancellationRequested();
        using var purchase = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        var previous = _current;
        _current = purchase;
        try
        {
            previous?.Cancel();
            var token = purchase.Token;
            // 화면이 닫혀도 외부 콜백이 완료되지 않을 수 있다. 상점의 입력 잠금은 즉시 돌려준다.
            await ShopEffectView.PlayPurchaseAsync(result, acquire, synergy, codex, token)
                .AttachExternalCancellation(token);
        }
        finally
        {
            if (_current == purchase)
            {
                _current = null;
            }
        }
    }
}
