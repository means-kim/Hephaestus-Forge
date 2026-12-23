using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

public class ForgeTeardownTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;
    private GameObject _external;

    [SetUp]
    public void Create()
    {
        _root = new GameObject("연출");
        _root.SetActive(false);
        _external = new GameObject("외부 참조", typeof(RectTransform));
    }

    [TearDown]
    public void Release()
    {
        Object.DestroyImmediate(_root);
        if (_external != null)
        {
            Object.DestroyImmediate(_external);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ResultRestoresSurvivorsInEitherOrder(bool externalFirst)
    {
        var view = _root.AddComponent<EnhanceResultEffectView>();
        // EditMode 어셈블리에 uGUI 참조를 추가하지 않고 실제 직렬화 필드 타입을 사용한다.
        Type image = typeof(EnhanceResultEffectView).GetField("_burst", Fields).FieldType;
        var shard = new GameObject("남은 파편", typeof(RectTransform));
        shard.transform.SetParent(_root.transform);
        Set(view, "_playEnhanceEffectUseCase", new PlayEnhanceEffectUseCase(null, null, null, null, null, null));
        Set(view, "_shakeRoot", _external.transform);
        Component burst = _external.AddComponent(image);
        Set(view, "_burst", burst);
        Array shards = Array.CreateInstance(image, 2);
        shards.SetValue(burst, 0);
        shards.SetValue(shard.AddComponent(image), 1);
        Set(view, "_shards", shards);
        _external.transform.localPosition = Vector3.one;
        if (externalFirst)
        {
            Object.DestroyImmediate(_external);
        }

        Disable(view);
        Assert.IsFalse(shard.activeSelf);
        if (!externalFirst)
        {
            Assert.AreEqual(Vector3.zero, _external.transform.localPosition);
            Object.DestroyImmediate(_external);
        }

        Disable(view);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 최종_축복은_정상_종료에서만_전용_음원을_활성으로_남긴다(bool completed)
    {
        _root.transform.SetParent(_external.transform, false);
        var layer = _root.AddComponent<BuffDestructionView>();
        var sound = new GameObject("Blessing").AddComponent<AudioSource>();
        sound.transform.SetParent(_root.transform, false);
        Set(layer, "_blessing", sound);
        _root.SetActive(true);
        Set(layer, "_played", true);

        layer.Close(completed);

        Assert.IsFalse(_root.activeSelf);
        Assert.AreEqual(completed, sound.gameObject.activeInHierarchy);
        Assert.AreEqual(completed, layer.HasBlessingTail);
        Assert.AreEqual(1f, sound.pitch);
        layer.StopBlessing();
        Assert.IsFalse(layer.HasBlessingTail);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 보호된_판정의_획득_이벤트는_축복이나_잠금을_시작하지_않는다(bool switchedBeforeUpdate)
    {
        var view = _root.AddComponent<BuffEffectView>();
        var layer = new GameObject("파괴");
        layer.transform.SetParent(_root.transform);
        Set(view, "_destruction", layer.AddComponent<BuffDestructionView>());
        Set(view, "_pool", Array.Empty<BuffBurstView>());
        Set(view, "_skip", _external.AddComponent(typeof(BuffEffectView).GetField("_skip", Fields).FieldType));
        _root.SetActive(true);
        Assert.IsTrue(view.isActiveAndEnabled);
        var status = new RequestStatusManager();
        var manager = new BuffManager(status, new BuffTimer(() => 0));
        view.Initialize(new BuffUseCase(manager), status);
        var previous = new UniTaskCompletionSource();
        if (switchedBeforeUpdate)
        {
            Set(view, "_session", manager.Presentation.BeginAccount());
            Set(view, "_finished", previous);
            Set(view, "_pause", manager.PauseTimer());
            Set(view, "_lock", status.LockInput());
            manager.Presentation.BeginAccount();
        }
        var events = new[] { new BuffEventDto { Type = "acquire", BuffId = "B01" } };
        var task = view.PlayAsync(events, false, false, true, true, null, null);
        Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
        Assert.IsFalse(view.IsPlaying);
        if (switchedBeforeUpdate)
        {
            Assert.AreEqual(UniTaskStatus.Succeeded, previous.Task.Status);
        }
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(manager.IsTimerPaused);
        Assert.IsNull(manager.Presentation.Changes());
    }

    [Test]
    public void 이전_계정의_잔해는_파괴_대기가_끝났어도_정리한다()
    {
        var status = new RequestStatusManager();
        var manager = new BuffManager(status, new BuffTimer(() => 0));
        var view = _root.AddComponent<BuffEffectView>();
        view.Initialize(new BuffUseCase(manager), status);
        Set(view, "_session", manager.Presentation.BeginAccount());
        Set(view, "_destruction", _external.AddComponent<BuffDestructionView>());
        Set(view, "_debrisOnly", true);
        manager.Presentation.BeginAccount();
        typeof(BuffEffectView).GetMethod("Update", Fields).Invoke(view, null);
        Assert.IsFalse(_external.activeSelf);
        Assert.IsFalse(view.IsPlaying);
        Assert.IsNull(manager.Presentation.Changes());
    }

    [TestCase(false, 1)]
    [TestCase(true, 4)]
    [TestCase(false, 0)]
    [TestCase(true, 0)]
    public void 획득_화면_정상_종료만_해당_종류의_저장_변경분을_남긴다(bool special, int count)
    {
        var status = new RequestStatusManager();
        var manager = new BuffManager(status, new BuffTimer(() => 0));
        var view = _root.AddComponent<BuffEffectView>();
        view.Initialize(new BuffUseCase(manager), status);
        var plan = new BuffEffectPlan(count, true, special, false, false);
        var done = new UniTaskCompletionSource();
        _external.SetActive(false);
        Set(view, "_bar", _external.AddComponent<BuffBarView>());
        Set(view, "_skip", _external.AddComponent(typeof(BuffEffectView).GetField("_skip", Fields).FieldType));
        Set(view, "_destruction", _root.AddComponent<BuffDestructionView>());
        Set(view, "_pool", Array.Empty<BuffBurstView>());
        Set(view, "_session", manager.Presentation.BeginAccount());
        Set(view, "_pause", manager.PauseTimer());
        Set(view, "_lock", status.LockInput());
        Set(view, "_finished", done);
        Set(view, "_plan", plan);
        Set(view, "_time", plan.Total);
        Set(view, "_spawned", count);
        var awards = (System.Collections.Generic.List<BuffEventDto>)typeof(BuffEffectView)
            .GetField("_awards", Fields).GetValue(view);
        for (int i = 0; i < count; i++)
        {
            awards.Add(new BuffEventDto { Type = "acquire", BuffId = $"B0{i + 1}" });
        }
        int watched = 0;
        view.Watched += final =>
        {
            Assert.AreEqual(special, final);
            watched++;
        };
        view.Skip();
        typeof(BuffEffectView).GetMethod("Update", Fields).Invoke(view, null);
        Disable(view);
        Assert.AreEqual(UniTaskStatus.Succeeded, done.Task.Status);
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(manager.IsTimerPaused);
        Assert.AreEqual(count == 0 ? 0 : 1, watched);
        var changes = manager.Presentation.Changes();
        Assert.AreEqual(count == 0, changes == null);
        Assert.AreEqual(count > 0 && special, changes?.Special == true);
        Assert.AreEqual(count > 0 && !special, changes?.Normal == true);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void 마지막_프레임_스킵은_입력을_소비하고_잠금을_한번만_반환한다(bool special)
    {
        var view = _root.AddComponent<BuffEffectView>();
        var plan = new BuffEffectPlan(4, true, special, true, true, hasInheritance: true);
        var pause = new Token();
        var input = new Token();
        var done = new UniTaskCompletionSource();
        var button = typeof(BuffEffectView).GetField("_skip", Fields).FieldType;
        Set(view, "_skip", _external.AddComponent(button));
        Set(view, "_destruction", _root.AddComponent<BuffDestructionView>());
        Set(view, "_pool", Array.Empty<BuffBurstView>());
        Set(view, "_finished", done);
        Set(view, "_pause", pause);
        Set(view, "_lock", input);
        Set(view, "_plan", plan);
        Set(view, "_time", plan.Total - 0.001f);
        int skipped = 0;
        view.SpecialSkipped += () => skipped++;
        Assert.IsTrue(view.ConsumeEnhanceInput());
        Assert.IsTrue(view.ConsumeEnhanceInput());
        Assert.AreEqual(0, input.Count);
        // 스킵 예약 후 Update가 먼저 와도 대기 중인 획득을 새로 시작하지 않는다.
        var awards = (System.Collections.Generic.List<BuffEventDto>)typeof(BuffEffectView)
            .GetField("_awards", Fields).GetValue(view);
        awards.Add(new BuffEventDto { Type = "acquire", BuffId = "B01" });
        Set(view, "_time", plan.Total);
        typeof(BuffEffectView).GetMethod("Update", Fields).Invoke(view, null);
        Assert.AreEqual(0, typeof(BuffEffectView).GetField("_spawned", Fields).GetValue(view));
        Assert.AreEqual(0, input.Count);
        typeof(BuffEffectView).GetMethod("LateUpdate", Fields).Invoke(view, null);
        Assert.IsFalse(view.IsPlaying);
        Assert.AreEqual(UniTaskStatus.Succeeded, done.Task.Status);
        Disable(view);
        Assert.AreEqual(special ? 1 : 0, skipped);
        Assert.AreEqual(1, pause.Count);
        Assert.AreEqual(1, input.Count);
    }

    [Test]
    public void 계정이_바뀌면_이전_파괴_잠금만_반환하고_시청을_기록하지_않는다()
    {
        var status = new RequestStatusManager();
        var manager = new BuffManager(status, new BuffTimer(() => 0));
        var view = _root.AddComponent<BuffEffectView>();
        view.Initialize(new BuffUseCase(manager), status);
        var done = new UniTaskCompletionSource();
        Set(view, "_session", manager.Presentation.BeginAccount());
        Set(view, "_finished", done);
        Set(view, "_pause", manager.PauseTimer());
        Set(view, "_lock", status.LockInput());
        Set(view, "_skipPending", true);
        int notifications = 0;
        view.Watched += _ => notifications++;
        view.SpecialSkipped += () => notifications++;
        manager.Presentation.BeginAccount();
        using (status.LockInput())
        {
            typeof(BuffEffectView).GetMethod("Update", Fields).Invoke(view, null);
            Assert.IsTrue(status.IsInputLocked);
            Assert.IsFalse(manager.IsTimerPaused);
            Assert.AreEqual(UniTaskStatus.Succeeded, done.Task.Status);
        }
        Assert.IsFalse(status.IsInputLocked);
        Assert.IsFalse(view.IsPlaying);
        Assert.IsNull(manager.Presentation.Changes());
        Assert.AreEqual(0, notifications);
    }

    [Test]
    public void DestroyedBuffLayersDoNotKeepInputOrTimerLocked()
    {
        var view = _root.AddComponent<BuffEffectView>();
        var pause = new Token();
        var input = new Token();
        var done = new UniTaskCompletionSource();
        Set(view, "_finished", done);
        Set(view, "_pause", pause);
        Set(view, "_lock", input);
        Set(view, "_shake", 1f);
        Set(view, "_shakeWrapper", _external.transform);
        Set(view, "_pool", new[] { _external.AddComponent<BuffBurstView>() });
        Set(view, "_destruction", _external.AddComponent<BuffDestructionView>());
        Object.DestroyImmediate(_external);

        Disable(view);
        Disable(view);
        Assert.AreEqual(1, pause.Count);
        Assert.AreEqual(1, input.Count);
        Assert.IsFalse(view.IsPlaying);
        Assert.AreEqual(UniTaskStatus.Succeeded, done.Task.Status);
    }

    [Test]
    public void SaleLosingOneSlotOrGoldTargetRecallsOnlyAffectedParticles()
    {
        var view = _root.AddComponent<SellEffectView>();
        RectTransform Child(string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(_external.transform, false);
            return (RectTransform)child.transform;
        }
        var first = Guid.NewGuid();
        var last = Guid.NewGuid();
        var sale = new SaleSummary(new SellResponseDto
        {
            SaleType = "bulk",
            TotalGold = 2,
            TotalEther = 1,
            Sold = new[]
            {
                new SoldItemDto { EquipmentId = first, Gold = 1 },
                new SoldItemDto { EquipmentId = last, Gold = 1, Ether = 1 }
            }
        }, new CurrencyBalance(new CurrencySnapshotDto { Gold = 2, Ether = 1 }),
            new[] { (first, 0), (last, 4) });
        var source = Child("첫 칸");
        Set(view, "_storageHighlights", new[] { source, null, null, null, Child("마지막 칸") });
        Set(view, "_goldIcon", Child("잔액"));
        var coins = new[] { Child("금화 1"), Child("금화 2") };
        var gems = new[] { Child("에테르") };
        foreach (var particle in coins)
        {
            particle.gameObject.SetActive(false);
        }
        gems[0].gameObject.SetActive(false);
        var pose = typeof(SellEffectView).GetMethod("Pose", Fields);
        void Draw(RectTransform[] pool, bool ether) =>
            pose.Invoke(view, new object[] { pool, pool.Length, sale, Vector3.zero, 0.75f, ether });

        Draw(coins, false);
        Draw(gems, true);
        Assert.IsTrue(coins[0].gameObject.activeSelf);
        source.gameObject.SetActive(false);
        Draw(coins, false);
        Assert.IsFalse(coins[0].gameObject.activeSelf);
        Assert.IsTrue(coins[1].gameObject.activeSelf);

        Set(view, "_goldIcon", null);
        Draw(coins, false);
        Draw(gems, true);
        Assert.IsFalse(coins[1].gameObject.activeSelf);
        Assert.IsTrue(gems[0].gameObject.activeSelf);
    }

    [Test]
    public void DisablingAfterLandingClearsSparksWithoutResettingNextPose()
    {
        var view = _root.AddComponent<NewEquipmentEffectView>();
        var spark = _external.AddComponent<ParticleSystem>();
        Set(view, "_equipment", _external.transform);
        Set(view, "_spark", spark);
        typeof(NewEquipmentEffectView).GetMethod("Land", Fields).Invoke(view, null);
        spark.Emit(1);
        Assert.Greater(spark.particleCount, 0);

        var nextPose = Vector3.one * 2;
        _external.transform.localScale = nextPose;
        Disable(view);
        Assert.AreEqual(0, spark.particleCount);
        Assert.AreEqual(nextPose, _external.transform.localScale);
    }

    [Test]
    public void EvolutionLosingEquipmentClearsRemainingFlash()
    {
        var view = _root.AddComponent<EvolutionEffectView>();
        var flash = _external.AddComponent<SpriteRenderer>();
        flash.color = Color.white;
        Set(view, "_flash", flash);
        Set(view, "_owner", Guid.NewGuid());
        typeof(EvolutionEffectView).GetMethod("Update", Fields).Invoke(view, null);
        Assert.AreEqual(Color.clear, flash.color);
        Assert.IsNull(typeof(EvolutionEffectView).GetField("_owner", Fields).GetValue(view));
    }

    [Test]
    public void LostLandingAndSaleTargetsDoNotBlockCleanup()
    {
        var landing = _root.AddComponent<NewEquipmentEffectView>();
        var evolution = _root.AddComponent<EvolutionEffectView>();
        Set(evolution, "_owner", Guid.NewGuid());
        Set(evolution, "_equipment", _external.transform);
        var sale = _root.AddComponent<SellEffectView>();
        var sound = _external.AddComponent<AudioSource>();
        Set(landing, "_playing", true);
        Set(landing, "_equipment", _external.transform);
        Set(landing, "_landSound", sound);
        Set(sale, "_playSaleEffectUseCase", new PlaySaleEffectUseCase(null, null, null));
        Set(sale, "_sound", sound);
        Set(sale, "_coins", new[] { (RectTransform)_external.transform });
        Object.DestroyImmediate(_external);

        Disable(landing);
        Disable(evolution);
        Disable(sale);
        Assert.AreEqual(false, typeof(NewEquipmentEffectView).GetField("_playing", Fields).GetValue(landing));
    }

    private static void Set(Component view, string field, object value)
    {
        view.GetType().GetField(field, Fields).SetValue(view, value);
    }

    private static void Disable(Component view)
    {
        view.GetType().GetMethod("OnDisable", Fields).Invoke(view, null);
    }

    private sealed class Token : IDisposable
    {
        public int Count { get; private set; }

        public void Dispose() => Count++;
    }
}
