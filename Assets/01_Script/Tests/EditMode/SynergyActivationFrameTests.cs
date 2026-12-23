using NUnit.Framework;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;

public class SynergyActivationFrameTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void InterruptedPurchaseDoesNotAdvanceToCodexOrReplayAfterNextPurchase(bool reopen)
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab"));
        try
        {
            var panel = root.GetComponentInChildren<SynergyPanelView>(true);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic;
            void Set(string name, object value) => typeof(SynergyPanelView).GetField(name, flags).SetValue(panel, value);
            var delayed = new UniTaskCompletionSource<SynergyStatus[]>();
            int reads = 0;
            int books = 0;
            Set("_status", new System.Func<UniTask<SynergyStatus[]>>(() =>
                ++reads == 1 ? delayed.Task : UniTask.FromResult(System.Array.Empty<SynergyStatus>())));
            Set("_summary", new System.Func<int, UniTask<RelicStatSummary>>(_ =>
                UniTask.FromResult(new RelicStatSummary(System.Array.Empty<UserRelicDto>()))));
            Set("_combo", new System.Func<int>(() => 0));
            Set("_rule", new System.Func<string, SynergyDto>(id => new SynergyDto { SynergyId = id }));
            Set("_config", new SynergyConfigDto { ReactivationDuration = 0m });

            ShopResponseDto Purchase(string id) => new ShopResponseDto
            {
                Synergy = new SynergyChangeDto
                {
                    Activated = new[] { new SynergyActivationDto { SynergyId = id, Tier = "reactivated_this_run" } }
                },
                CodexEvents = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>("[{}]")
            };
            UniTask Play(ShopResponseDto response) => ShopEffectView.PlayPurchaseAsync(response,
                _ => UniTask.CompletedTask, panel.CompleteAsync, _ =>
                {
                    books++;
                    return UniTask.CompletedTask;
                });

            var first = Purchase("S01");
            var pending = Play(first);
            Assert.Catch<System.OperationCanceledException>(() => Play(first).GetAwaiter().GetResult());
            if (reopen)
            {
                typeof(SynergyPanelView).GetMethod("OnDisable", flags).Invoke(panel, null);
                delayed.TrySetResult(System.Array.Empty<SynergyStatus>());
            }
            Play(Purchase("S02")).GetAwaiter().GetResult();
            if (!reopen)
            {
                delayed.TrySetResult(System.Array.Empty<SynergyStatus>());
            }
            Assert.Catch<System.OperationCanceledException>(() => pending.GetAwaiter().GetResult());
            Assert.Catch<System.OperationCanceledException>(() => Play(first).GetAwaiter().GetResult());
            Assert.AreEqual(1, books);
            Play(Purchase("S01")).GetAwaiter().GetResult();
            Assert.AreEqual(2, books);
            Assert.AreEqual(3, reads);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("_overlay")]
    [TestCase("_heading")]
    [TestCase("_wave")]
    [TestCase("_badges")]
    [TestCase("_slotGlows")]
    public void DisableUnblocksOriginalOverlayWhenReferenceIsLost(string field)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab");
        var root = Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponentInChildren<SynergyActivationEffectView>(true);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance;
            var type = typeof(SynergyActivationEffectView);
            type.GetMethod("Awake", flags).Invoke(view, null);
            var overlay = (CanvasGroup)type.GetField("_overlay", flags).GetValue(view);
            overlay.blocksRaycasts = true;
            overlay.alpha = 1;
            type.GetField("_blockingOverlay", flags).SetValue(view, overlay);
            type.GetField(field, flags).SetValue(view, null);
            type.GetMethod("OnDisable", flags).Invoke(view, null);
            Assert.IsFalse(overlay.blocksRaycasts);
            Assert.That(overlay.alpha, Is.Zero);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase(1.5f)]
    [TestCase(0.5f)]
    [TestCase(0.3f)]
    public void StagesFollowCompletionOrder(float duration)
    {
        var dim = new SynergyActivationFrame(duration * 0.05f, duration);
        Assert.That(dim.Overlay, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(dim.Glow, Is.Zero);

        var slots = new SynergyActivationFrame(duration * 0.2f, duration);
        Assert.That(slots.Glow, Is.Positive);
        Assert.That(slots.Wave, Is.Zero);

        var wave = new SynergyActivationFrame(duration * 0.27f, duration);
        Assert.That(wave.Wave, Is.Positive);
        Assert.That(wave.Title, Is.Zero);

        var title = new SynergyActivationFrame(duration / 3f, duration);
        Assert.That(title.Title, Is.Positive);
        Assert.That(title.AccentStarted, Is.False);
        Assert.That(title.SealPulse, Is.Zero);

        var peak = new SynergyActivationFrame(duration * 0.6f, duration);
        Assert.That(peak.Title, Is.EqualTo(1f));
        Assert.That(peak.AccentStarted, Is.True);
        Assert.That(peak.AccentFinished, Is.False);
        Assert.That(peak.SealPulse, Is.Positive);

        var fade = new SynergyActivationFrame(duration * 0.8f, duration);
        Assert.That(fade.AccentFinished, Is.True);
        Assert.That(fade.SealPulse, Is.Zero);
        Assert.That(fade.Title, Is.InRange(0.01f, 0.99f));
        Assert.That(fade.Overlay, Is.EqualTo(1f));

        var restore = new SynergyActivationFrame(duration * 0.95f, duration);
        Assert.That(restore.Title, Is.Zero);
        Assert.That(restore.Glow, Is.Zero);
        Assert.That(restore.Overlay, Is.EqualTo(0.5f).Within(0.001f));
    }

    [TestCase(0f)]
    [TestCase(1.5f)]
    [TestCase(2f)]
    public void FinishedFrameIsHidden(float elapsed)
    {
        var frame = new SynergyActivationFrame(elapsed, elapsed == 0f ? 0f : 1.5f);
        Assert.That(frame.Overlay, Is.Zero);
        Assert.That(frame.Title, Is.Zero);
        Assert.That(frame.Glow, Is.Zero);
    }
}
