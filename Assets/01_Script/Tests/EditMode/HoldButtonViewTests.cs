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

    [Test]
    public void 진입_전에_누른_Space와_선택_전의_입력을_이어받지_않는다()
    {
        _button.SetEntering(true);
        Space(true, false, false);
        Space(true, true, true);
        Pointer("OnPointerDown");
        _button.SetEntering(false);
        Space(true, true, true);
        Advance(2);
        Space(true, false, false);
        Space(false, true, true);
        Space(true, true, false);
        Advance(2);
        Assert.IsFalse(_button.HasPendingInput);
        Assert.Zero(_completed);

        Space(true, false, false);
        Space(true, true, true);
        Advance(1.49f);
        Assert.Zero(_completed);
        Assert.IsTrue(_button.HasPendingInput);
        Advance(0.01f);
        Space(true, true, false);
        Advance(2);
        Assert.AreEqual(1, _completed);
    }

    [TestCase("CancelHold")]
    [TestCase("OnApplicationFocus")]
    [TestCase("OnApplicationPause")]
    [TestCase("OnDeselect")]
    public void 선택한_Space_홀드는_중단_후_다시_눌러야_한다(string reason)
    {
        int starts = 0;
        int cancels = 0;
        _button.HoldStarted += () => starts++;
        _button.HoldCanceled += () => cancels++;
        Space(true, false, false);
        Space(true, true, true);
        Advance(1.49f);
        switch (reason)
        {
            case "OnApplicationFocus":
                Invoke(reason, false);
                Invoke(reason, true);
                break;
            case "OnApplicationPause":
                Invoke(reason, true);
                Invoke(reason, false);
                break;
            case "OnDeselect":
                Pointer(reason);
                break;
            default:
                _button.CancelHold();
                break;
        }
        Assert.Zero(Fill);
        Space(true, true, false);
        Advance(2);
        Assert.Zero(_completed);
        Space(true, false, false);
        Space(true, true, true);
        Advance(1.5f);
        _button.CancelHold();
        Assert.AreEqual(2, starts);
        Assert.AreEqual(1, cancels);
        Assert.AreEqual(1, _completed);
    }

    [Test]
    public void Space만_놓으면_진행도가_사라지고_같은_선택에서_새로_시작한다()
    {
        int cancels = 0;
        _button.HoldCanceled += () => cancels++;
        Space(true, false, false);
        Space(true, true, true);
        Advance(1.49f);
        Space(true, false, false);
        Assert.Zero(Fill);
        Space(true, true, true);
        Advance(0.01f);
        Assert.Zero(_completed);
        Advance(1.49f);
        Space(true, false, false);
        Assert.AreEqual(1, cancels);
        Assert.AreEqual(1, _completed);
    }

    [Test]
    public void 포인터와_Space가_겹쳐도_처음_누른_입력만_진행한다()
    {
        int starts = 0;
        int cancels = 0;
        _button.HoldStarted += () => starts++;
        _button.HoldCanceled += () => cancels++;
        Space(true, false, false);
        Pointer("OnPointerDown");
        Space(true, true, true);
        Advance(1);
        Pointer("OnPointerUp");
        Space(true, true, false);
        Advance(1);
        Assert.Zero(Fill);
        Space(true, false, false);
        Space(true, true, true);
        Advance(1);
        Pointer("OnPointerDown");
        Pointer("OnPointerExit");
        Pointer("OnPointerUp");
        Advance(0.5f);
        Assert.AreEqual(2, starts);
        Assert.AreEqual(1, cancels);
        Assert.AreEqual(1, _completed);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 막힌_동안의_홀드는_풀린_뒤에_이어지지_않는다(bool pointer)
    {
        bool allowed = false;
        _button.CanHold = () => allowed;
        Space(true, false, false);
        Press();
        Assert.IsFalse(_button.HasPendingInput);
        allowed = true;
        Space(true, true, false);
        Advance(2);
        Assert.Zero(_completed);

        // 진행 중에 막히면 취소하고, 풀린 뒤에도 새로 눌러야 한다.
        Space(true, false, false);
        Press();
        Advance(1.49f);
        allowed = false;
        Invoke("CancelBlocked");
        Assert.Zero(Fill);
        allowed = true;
        Space(true, true, false);
        Advance(2);
        Assert.Zero(_completed);

        Space(true, false, false);
        Press();
        Advance(1.5f);
        Assert.AreEqual(1, _completed);

        void Press()
        {
            if (pointer)
            {
                Pointer("OnPointerDown");
                return;
            }
            Space(true, true, true);
        }
    }

    private void Space(bool selected, bool held, bool pressed) =>
        typeof(HoldButtonView).GetMethod("ReadSpace", Private).Invoke(_button, new object[] { selected, held, pressed });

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
