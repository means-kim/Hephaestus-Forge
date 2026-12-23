using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class HoldButtonViewTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;
    private HoldButtonView _button;
    private Component _fill;
    private object _pointer;
    private int _completed;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("FinalHold", typeof(RectTransform));
        _button = _root.AddComponent<HoldButtonView>();
        // EditMode 어셈블리에는 uGUI 직접 참조가 없다.
        var fill = typeof(HoldButtonView).GetField("_fill", Private);
        _fill = _root.AddComponent(fill.FieldType);
        fill.SetValue(_button, _fill);
        var down = typeof(HoldButtonView).GetMethod("OnPointerDown");
        _pointer = Activator.CreateInstance(down.GetParameters()[0].ParameterType, new object[] { null });
        _completed = 0;
        _button.Completed += () => _completed++;
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_root);

    [TestCase("OnApplicationFocus")]
    [TestCase("OnApplicationPause")]
    [TestCase("OnDisable")]
    [TestCase("OnPointerExit")]
    [TestCase("OnPointerUp")]
    [TestCase("CancelHold")]
    public void 중단하면_복귀한_뒤에도_새로_누를_때까지_완료하지_않는다(string reason)
    {
        Pointer("OnPointerDown");
        Advance(1.49f);
        Assert.That(_completed, Is.Zero);
        Assert.That(Fill, Is.GreaterThan(0f));

        switch (reason)
        {
            case "OnApplicationFocus":
                Invoke(reason, false);
                break;
            case "OnApplicationPause":
                Invoke(reason, true);
                break;
            case "OnDisable":
                _button.enabled = false;
                Invoke(reason);
                break;
            case "CancelHold":
                _button.CancelHold();
                break;
            default:
                Pointer(reason);
                break;
        }

        Assert.That(Fill, Is.Zero);
        Advance(0.02f);
        Assert.That(_completed, Is.Zero);
        _button.enabled = true;
        Invoke("OnApplicationFocus", true);
        Invoke("OnApplicationPause", false);
        Advance(2f);
        Assert.That(_completed, Is.Zero);
        AssertFreshHold();
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(90)]
    [TestCase(120)]
    [TestCase(144)]
    public void 여러_프레임으로_나눠도_1초_반에_한번만_완료한다(int fps)
    {
        Pointer("OnPointerDown");
        int frames = fps * 3 / 2;
        for (int i = 1; i < frames; i++)
        {
            Advance(1f / fps);
        }

        Assert.That(_completed, Is.Zero);
        Advance(1f / fps);
        Assert.That(_completed, Is.EqualTo(1));
        Advance(1f / fps);
        Assert.That(_completed, Is.EqualTo(1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 포커스와_일시정지가_모두_풀려야_새_입력을_받는다(bool focusFirst)
    {
        Pointer("OnPointerDown");
        Advance(1.49f);
        Invoke("OnApplicationFocus", false);
        Invoke("OnApplicationPause", true);

        if (focusFirst)
        {
            Invoke("OnApplicationFocus", true);
        }
        else
        {
            Invoke("OnApplicationPause", false);
        }
        Pointer("OnPointerDown");
        Advance(1.5f);
        Assert.That(_completed, Is.Zero);
        Invoke("OnApplicationFocus", true);
        Invoke("OnApplicationPause", false);
        AssertFreshHold();
    }

    private void AssertFreshHold()
    {
        Pointer("OnPointerDown");
        Advance(1.49f);
        Assert.That(_completed, Is.Zero);
        Advance(0.01f);
        Assert.That(_completed, Is.EqualTo(1));
        Assert.That(Fill, Is.Zero);
        Advance(2f);
        Pointer("OnPointerUp");
        _button.CancelHold();
        Assert.That(_completed, Is.EqualTo(1));
    }

    private float Fill => (float)_fill.GetType().GetProperty("fillAmount").GetValue(_fill);

    private void Pointer(string method) => typeof(HoldButtonView).GetMethod(method).Invoke(_button, new[] { _pointer });

    private void Advance(float seconds) => Invoke("Advance", seconds);

    private void Invoke(string method, object value = null)
    {
        typeof(HoldButtonView).GetMethod(method, Private).Invoke(_button, value == null ? null : new[] { value });
    }
}
