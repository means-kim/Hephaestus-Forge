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
        Assert.That(offset, Is.Not.EqualTo(_origin));
        Advance(0.03f);
        Assert.That(_hammer.localRotation, Is.EqualTo(contact));
        Assert.That(_frame.anchoredPosition, Is.Not.EqualTo(offset));
        for (int i = 0; i < 10; i++)
        {
            _view.Strike();
            Advance(0.2f);
        }
        Advance(1f);
        AssertRest();
    }

    [Test]
    public void LatestStageWinsAndRestoreCancelsImpact()
    {
        _view.ShowStage(3, true);
        Advance(0.1f);
        _view.ShowStage(7, true);
        Advance(0.36f);
        Assert.That(_frame.localScale.x, Is.GreaterThan(_scale.x));
        _view.ShowStage(7, true);
        Advance(0.4f);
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
        Advance(0.36f);
        Assert.AreEqual(0.5f, gods.alpha, 0.001f);
        Assert.IsFalse(gods.blocksRaycasts);
        Assert.IsFalse(pattern.interactable);
        _view.ShowStage(8, true);
        Assert.AreEqual(0.5f, gods.alpha, 0.001f);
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
