using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ForgeMotionTests
{
    private ForgeStageView _view;
    private RectTransform _frame;
    private Transform _hammer;
    private Vector2 _origin;
    private Vector3 _scale;
    private Quaternion _rest;

    [SetUp]
    public void SetUp()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/ForgeStage.prefab");
        _frame = (RectTransform)Object.Instantiate(prefab).transform;
        _hammer = _frame.Find("Hammer");
        _view = _frame.GetComponent<ForgeStageView>();
        _origin = _frame.anchoredPosition = new Vector2(10f, 5f);
        _scale = _frame.localScale = Vector3.one * 0.9f;
        _rest = _hammer.localRotation;
        InvokeView("Awake");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_frame.gameObject);
    }

    [Test]
    public void ContactPausesOnlyHammerAndRepeatedStrikesSettle()
    {
        _view.Strike();
        Advance(0.14f);
        Quaternion contact = _hammer.localRotation;
        Vector2 offset = _frame.anchoredPosition;
        Assert.That(contact, Is.Not.EqualTo(_rest));
        Assert.That(offset, Is.EqualTo(_origin));
        Advance(0.03f);
        Assert.That(_hammer.localRotation, Is.EqualTo(contact));
        Assert.That(_frame.anchoredPosition, Is.EqualTo(offset));
        for (int i = 0; i < 10; i++)
        {
            _view.Strike();
            Advance(0.2f);
        }
        Advance(1f);
        AssertRest();
    }

    [Test]
    public void HammerShowsOnlyWhileSwinging()
    {
        Assert.IsFalse(HammerVisible);
        _view.ShowStage(1);
        _view.ShowStage(3, true);
        Advance(0.1f);
        Assert.IsFalse(HammerVisible);

        _view.Strike();
        Assert.IsTrue(HammerVisible);
        Advance(0.14f);
        Assert.IsTrue(HammerVisible);
        // 연속 타격은 중간에 깜빡이지 않고 마지막 타격 뒤에 숨는다.
        _view.Strike();
        Advance(0.4f);
        Assert.IsTrue(HammerVisible);
        Advance(0.04f);
        Assert.IsFalse(HammerVisible);
        Advance(1f);
        Assert.IsFalse(HammerVisible);
    }

    [Test]
    public void CancelRestoreAndDisableHideHammer()
    {
        _view.ShowStage(1);
        foreach (System.Action stop in new System.Action[]
            { _view.CancelStrike, () => _view.ShowStage(1), () => InvokeView("OnDisable") })
        {
            _view.Strike();
            Advance(0.1f);
            Assert.IsTrue(HammerVisible);
            stop();
            Assert.IsFalse(HammerVisible);
            Advance(0.1f);
            Assert.IsFalse(HammerVisible);
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FinalStrikeShowsHammerUntilItEnds(bool completed)
    {
        const System.Reflection.BindingFlags Flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var impact = _frame.gameObject.AddComponent<FinalImpactView>();
        var strike = typeof(FinalImpactView).GetField("_strike", Flags);
        var ended = typeof(FinalImpactView).GetField("StrikeEnded", Flags);
        typeof(ForgeStageView).GetField("_finalImpact", Flags).SetValue(_view, impact);
        for (int i = 0; i < 2; i++)
        {
            strike.SetValue(impact, System.Activator.CreateInstance(strike.FieldType));
            Advance(0.1f);
            Advance(0.5f);
            _view.CancelStrike();
            Assert.IsTrue(HammerVisible);

            strike.SetValue(impact, null);
            ((System.Action<bool>)ended.GetValue(impact)).Invoke(completed);
            Assert.IsFalse(HammerVisible);
            Assert.IsNull(ended.GetValue(impact));
        }
    }

    private bool HammerVisible => _hammer.GetComponent<CanvasGroup>().alpha > 0f;

    [TestCase(0.07f)]
    [TestCase(0.18f)]
    [TestCase(0.46f)]
    public void CancelStrikeClearsContactButKeepsGrowth(float age)
    {
        _view.ShowStage(1);
        _view.ShowStage(7, true);
        _view.Strike();
        Advance(age);
        var previous = _frame.Find("Previous").GetComponent<UnityEngine.UI.Image>();
        float alpha = previous.color.a;
        _view.CancelStrike();
        _view.CancelStrike();
        Assert.AreEqual(_rest, _hammer.localRotation);
        Assert.AreEqual(alpha, previous.color.a);
        Assert.IsTrue(previous.enabled);
        var fields = new SerializedObject(_view);
        const System.Reflection.BindingFlags Flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        foreach (string field in new[] { "_sparks", "_light" })
        {
            var effect = fields.FindProperty(field).objectReferenceValue;
            Assert.AreEqual(1f, effect.GetType().GetField("_age", Flags).GetValue(effect));
        }
        Advance(0.15f);
        Assert.AreEqual(_rest, _hammer.localRotation);
        Assert.Less(previous.color.a, alpha);
        Advance(2f);
        AssertRest();
        AssertStage("BG07_");
    }

    [TestCase(2, 0.4f)]
    [TestCase(3, 0.5f)]
    [TestCase(4, 0.7f)]
    [TestCase(5, 1f)]
    [TestCase(6, 1.5f)]
    [TestCase(7, 2f)]
    public void FirstGrowthEndsAtStageBoundary(int stage, float seconds)
    {
        _view.ShowStage(1);
        _view.ShowStage(stage, true);
        var previous = (Behaviour)new SerializedObject(_view).FindProperty("_previous").objectReferenceValue;
        Advance(seconds * 0.5f);
        Assert.IsTrue(previous.enabled);
        _view.ShowStage(stage - 1, true);
        Advance(seconds * 0.5f);
        AssertRest();
        AssertStage($"BG{stage:00}_");
    }

    [Test]
    public void LatestStageWinsAndRestoreCancelsImpact()
    {
        _view.ShowStage(3, true);
        Advance(0.1f);
        _view.ShowStage(7, true);
        Advance(1f);
        Assert.That(_frame.localScale, Is.EqualTo(_scale));
        _view.ShowStage(7, true);
        Advance(1f);
        AssertRest();
        AssertStage("BG07_");
        _view.Strike();
        Advance(0.15f);
        _view.ShowStage(2);
        AssertRest();
        AssertStage("BG02_");
    }

    [Test]
    public void InterruptedGrowthKeepsCurrentLightingAndRestoreClearsDecorations()
    {
        var gods = new GameObject("Gods", typeof(CanvasGroup)).GetComponent<CanvasGroup>();
        var pattern = new GameObject("Pattern", typeof(CanvasGroup)).GetComponent<CanvasGroup>();
        gods.transform.SetParent(_frame);
        pattern.transform.SetParent(_frame);
        var fields = new SerializedObject(_view);
        fields.FindProperty("_silhouettes").objectReferenceValue = gods;
        fields.FindProperty("_pattern").objectReferenceValue = pattern;
        fields.ApplyModifiedPropertiesWithoutUndo();

        _view.ShowStage(1);
        _view.ShowStage(7, true);
        Advance(1f);
        Assert.AreEqual(0.5f, gods.alpha, 0.001f);
        Assert.IsFalse(gods.blocksRaycasts);
        Assert.IsFalse(pattern.interactable);
        _view.ShowStage(8, true);
        Assert.AreEqual(0, gods.alpha, 0.001f);
        InvokeView("OnDisable");
        Assert.AreEqual(0, gods.alpha);
        Assert.AreEqual(0, pattern.alpha);
        AssertStage("BG08_");
        _view.ShowStage(6);
        Assert.Greater(gods.alpha, 0);
        _view.ShowStage(1);
        Assert.AreEqual(0, gods.alpha);
        Assert.AreEqual(0, pattern.alpha);
        AssertRest();
    }

    [Test]
    public void ForgeBrightensUntilTheFinalFireSettles()
    {
        for (int stage = 2; stage <= 7; stage++)
        {
            var previous = ForgeLighting.At(stage - 1);
            var current = ForgeLighting.At(stage);
            Assert.Greater(current.Heat, previous.Heat);
            Assert.Greater(current.Brightness, previous.Brightness);
        }
        Assert.Less(ForgeLighting.At(8).Heat, ForgeLighting.At(7).Heat);
        Assert.AreEqual(ForgeLighting.At(7).Brightness, ForgeLighting.At(8).Brightness, 0.001f);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FinalBackgroundWaitsForNeutralStrike(bool completed)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var impact = _frame.gameObject.AddComponent<FinalImpactView>();
        var strike = typeof(FinalImpactView).GetField("_strike", flags);
        strike.SetValue(impact, System.Activator.CreateInstance(strike.FieldType));
        typeof(ForgeStageView).GetField("_finalImpact", flags).SetValue(_view, impact);

        _view.ShowStage(7);
        _view.Strike();
        _view.ShowStage(8, true);
        Advance(0.14f);
        AssertStage("BG07_");
        Assert.That(_hammer.localRotation, Is.EqualTo(_rest));
        strike.SetValue(impact, null);
        var ended = typeof(FinalImpactView).GetField("StrikeEnded", flags);
        ((System.Action<bool>)ended.GetValue(impact)).Invoke(completed);
        AssertStage(completed ? "BG08_" : "BG07_");
        Assert.IsNull(ended.GetValue(impact));
    }

    [TestCase(0f)]
    [TestCase(0.7f)]
    [TestCase(0.8f)]
    [TestCase(0.9f)]
    public void FinalHammerOwnsPoseAndLeavesNoQueuedSwing(float age)
    {
        const System.Reflection.BindingFlags Flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var impact = _frame.gameObject.AddComponent<FinalImpactView>();
        var anvil = _frame.Find("Anvil");
        var scale = anvil.localScale;
        var type = typeof(FinalImpactView);
        var strike = type.GetField("_strike", Flags);
        strike.SetValue(impact, System.Activator.CreateInstance(strike.FieldType));
        type.GetField("_hammer", Flags).SetValue(impact, _hammer);
        type.GetField("_rest", Flags).SetValue(impact, _rest);
        type.GetField("_anvil", Flags).SetValue(impact, anvil);
        type.GetField("_anvilScale", Flags).SetValue(impact, scale);
        typeof(ForgeStageView).GetField("_finalImpact", Flags).SetValue(_view, impact);
        void Draw(float time) => type.GetMethod("DrawStrike", Flags).Invoke(impact, new object[] { time });

        Draw(0);
        _view.Strike();
        if (age > 0)
        {
            Draw(age);
            var pose = _hammer.localRotation;
            Assert.AreNotEqual(_rest, pose);
            Advance(0.1f);
            Assert.AreEqual(pose, _hammer.localRotation);
            Assert.AreEqual(scale * 1.15f, anvil.localScale);
        }
        strike.SetValue(impact, null);
        Draw(1);
        Advance(0.1f);
        Assert.AreEqual(_rest, _hammer.localRotation);
        Assert.AreEqual(scale, anvil.localScale);
        _view.Strike();
        Advance(0.1f);
        Assert.AreNotEqual(_rest, _hammer.localRotation);
    }

    [Test]
    public void DisableClearsGrowthAndStrike()
    {
        _view.ShowStage(8, true);
        _view.Strike();
        Advance(0.16f);
        InvokeView("OnDisable");
        AssertRest();
        Advance(0.2f);
        AssertRest();
        AssertStage("BG08_");
    }

    private void Advance(float seconds)
    {
        InvokeView("Advance", seconds);
    }

    private void InvokeView(string method, params object[] arguments)
    {
        const System.Reflection.BindingFlags Flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(ForgeStageView).GetMethod(method, Flags).Invoke(_view, arguments);
    }

    [Test]
    public void GrowthArtUsesExistingClockAndRestoreSkipsOneShots()
    {
        var fields = new SerializedObject(_view);
        var art = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>("Assets/07_Data/GameFeelArtCatalog.asset");
        fields.FindProperty("_gameFeelArt").objectReferenceValue = art;
        fields.ApplyModifiedPropertiesWithoutUndo();
        _view.ShowStage(5);
        var lava = _frame.Find("Background/SS18").GetComponent<UnityEngine.UI.Image>();
        Assert.That(lava.raycastTarget, Is.False);
        Advance(0.15f);
        Assert.That(lava.sprite, Is.SameAs(art.Find("SS18").FrameAt(0.15f)));
        Assert.That(_frame.Find("UI32"), Is.Null);
        _view.ShowStage(7, true);
        Advance(1.25f);
        Assert.That(_frame.Find("Background/SS19"), Is.Null);
        var plate = _frame.Find("UI32").GetComponent<UnityEngine.UI.Image>();
        Assert.That(lava.enabled, Is.False);
        Advance(0.25f);
        var rift = _frame.Find("Background/SS19").GetComponent<UnityEngine.UI.Image>();
        var previous = _frame.Find("Previous").GetComponent<UnityEngine.UI.Image>();
        Assert.That(previous.color.a, Is.LessThan(0.2f));
        Assert.That(rift.sprite, Is.SameAs(art.Find("SS19").FrameAt(0)));
        Assert.That(rift.enabled && plate.enabled, Is.True);
        Advance(0.45f);
        Assert.That(rift.sprite, Is.SameAs(art.Find("SS19").FrameAt(0.45f)));
        Assert.That(plate.enabled, Is.True);
        Advance(0.05f);
        Assert.That(rift.enabled, Is.False);
        _view.ShowStage(5);
        _view.ShowStage(7, true);
        Advance(1.6f);
        Assert.That(rift.enabled, Is.True);
        _view.ShowStage(7);
        Assert.That(plate.enabled, Is.False);
        Assert.That(rift.enabled, Is.False);
    }

    private void AssertRest()
    {
        Assert.That(_frame.anchoredPosition, Is.EqualTo(_origin));
        Assert.That(_frame.localScale, Is.EqualTo(_scale));
        Assert.That(_hammer.localRotation, Is.EqualTo(_rest));
        var fields = new SerializedObject(_view);
        var previous = (Behaviour)fields.FindProperty("_previous").objectReferenceValue;
        Assert.That(previous.enabled, Is.False);
        var sparks = new SerializedObject(fields.FindProperty("_sparks").objectReferenceValue);
        Assert.That(sparks.FindProperty("_spark").objectReferenceValue.name, Is.EqualTo("FX01_Spark"));
        var light = new SerializedObject(fields.FindProperty("_light").objectReferenceValue);
        Assert.That(light.FindProperty("m_RaycastTarget").boolValue, Is.False);
    }

    private void AssertStage(string prefix)
    {
        var fields = new SerializedObject(_view);
        var background = new SerializedObject(fields.FindProperty("_background").objectReferenceValue);
        Assert.That(background.FindProperty("m_Sprite").objectReferenceValue.name, Does.StartWith(prefix));
    }
}
