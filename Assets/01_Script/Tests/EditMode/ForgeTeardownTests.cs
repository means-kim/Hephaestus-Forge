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
