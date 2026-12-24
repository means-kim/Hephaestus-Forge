using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class TargetPressGuardTests
{
    private GameObject _root;
    private TargetPressGuard _guard;
    private Component _button;
    private object _pointer;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("Target", typeof(RectTransform));
        // EditMode 어셈블리에는 uGUI 직접 참조가 없다.
        var button = typeof(TargetLevelPanel).GetField("_enableButton", BindingFlags.Instance | BindingFlags.NonPublic);
        _button = _root.AddComponent(button.FieldType);
        _guard = _root.AddComponent<TargetPressGuard>();
        var down = typeof(TargetPressGuard).GetMethod("OnPointerDown");
        _pointer = Activator.CreateInstance(down.GetParameters()[0].ParameterType, new object[] { null });
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_root);

    [TestCase(false)]
    [TestCase(true)]
    public void 잠겼을_때_누른_입력만_클릭에서_뺀다(bool interactable)
    {
        Press(interactable);
        // 놓기 전에 잠금이 풀려도 누를 때의 상태를 따른다.
        Interactable = true;
        Assert.AreEqual(interactable, Eligible);
    }

    [Test]
    public void 회차에_다시_들어오면_누르고_있던_입력을_버리고_다음_입력은_받는다()
    {
        Press(true);
        _guard.Drop();
        Assert.IsFalse(Eligible);

        Press(true);
        Assert.IsTrue(Eligible);
    }

    [TestCase("OnPointerUp")]
    [TestCase("OnDisable")]
    public void 끝난_누름은_같은_포인터로_누른_다른_버튼을_취소하지_않는다(string end)
    {
        Press(true);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        typeof(TargetPressGuard).GetMethod(end, flags).Invoke(_guard, end == "OnPointerUp" ? new[] { _pointer } : null);
        Assert.AreEqual(end == "OnPointerUp", Eligible);

        // 입력 모듈은 다른 버튼을 누를 때도 같은 데이터를 다시 쓴다.
        Eligible = true;
        _guard.Drop();
        Assert.IsTrue(Eligible);
    }

    private bool Interactable
    {
        set => _button.GetType().GetProperty("interactable").SetValue(_button, value);
    }

    private bool Eligible
    {
        get => (bool)_pointer.GetType().GetProperty("eligibleForClick").GetValue(_pointer);
        set => _pointer.GetType().GetProperty("eligibleForClick").SetValue(_pointer, value);
    }

    // 입력 모듈은 누를 때마다 클릭 가능 표시를 켠 뒤 처리기를 부른다.
    private void Press(bool interactable)
    {
        Interactable = interactable;
        Eligible = true;
        typeof(TargetPressGuard).GetMethod("OnPointerDown").Invoke(_guard, new[] { _pointer });
    }
}
