using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ContentTeardownTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;

    [SetUp]
    public void SetUp() => _root = new GameObject("Content", typeof(RectTransform));

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    private RectTransform Child()
    {
        var child = new GameObject("Part", typeof(RectTransform));
        child.transform.SetParent(_root.transform, false);
        return (RectTransform)child.transform;
    }

    private static void Set(object view, string name, object value) =>
        view.GetType().GetField(name, Flags).SetValue(view, value);

    private static T Get<T>(object view, string name) =>
        (T)view.GetType().GetField(name, Flags).GetValue(view);

    private static void Call(object view, string name) =>
        view.GetType().GetMethod(name, Flags).Invoke(view, null);

    [Test]
    public void SigningOutRestoresHiddenEquipmentOnlyOnce()
    {
        var binder = _root.AddComponent<BuffEffectBinder>();
        var equipment = Child();
        var broken = Child().gameObject.AddComponent<Image>();
        equipment.localScale = Vector3.zero;
        Set(binder, "_equipment", equipment);
        Set(binder, "_brokenEquipment", broken);
        Set(binder, "_hiddenScale", Vector3.one * 2);
        Call(binder, "Forget");
        Assert.IsFalse(broken.enabled);
        Assert.AreEqual(Vector3.one * 2, equipment.localScale);

        equipment.localScale = Vector3.one;
        Call(binder, "RestoreEquipment");
        Assert.AreEqual(Vector3.one, equipment.localScale);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void FlipRestoresSurvivingHalfWhenOtherHalfIsDestroyed(bool removeBack)
    {
        var flip = _root.AddComponent<ShopFlipView>();
        var card = Child();
        var back = Child().gameObject.AddComponent<Image>();
        var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        try
        {
            back.sprite = sprite;
            back.color = Color.magenta;
            card.localScale = Vector3.one * 2;
            Set(flip, "_cards", new[] { card });
            Set(flip, "_backs", new[] { back });
            flip.Begin(new[] { 0 }, true);
            flip.Draw(0.4f);
            Assert.AreNotEqual(Vector3.one * 2, card.localScale);
            Object.DestroyImmediate(removeBack ? back.gameObject : card.gameObject);
            Call(flip, "OnDisable");
            flip.Stop();
            if (removeBack)
            {
                Assert.AreEqual(Vector3.one * 2, card.localScale);
            }
            else
            {
                Assert.AreEqual(Color.magenta, back.color);
                Assert.IsFalse(back.enabled);
            }
        }
        finally
        {
            Object.DestroyImmediate(sprite);
        }
    }

    [Test]
    public void CodexTurnRestoresRemainingPartsAndRepeatedReveal()
    {
        var effects = _root.AddComponent<CodexPageEffectsView>();
        var page = Child();
        var seal = Child();
        var icon = Child().gameObject.AddComponent<Image>();
        icon.color = Color.cyan;
        Set(effects, "_sheet", page);
        Set(effects, "_seals", new[] { seal });
        effects.Turn(1, 0);
        effects.Reveal(icon);
        effects.Reveal(icon);
        Object.DestroyImmediate(seal.gameObject);
        Call(effects, "OnDisable");
        Assert.AreEqual(Vector3.one, page.localScale);
        Assert.AreEqual(Quaternion.identity, page.localRotation);
        Assert.AreEqual(Color.cyan, icon.color);
        effects.Turn(-1, 0);
        Object.DestroyImmediate(page.gameObject);
        effects.Stop();
    }

    [Test]
    public void StorageDragRestoresWithoutBarOrImage()
    {
        var drag = _root.AddComponent<StorageDragController>();
        var image = Child().gameObject.AddComponent<CanvasGroup>();
        Set(drag, "_image", image);
        Set(drag, "_origin", Vector3.right);
        Set(drag, "_originalAlpha", 0.4f);
        Set(drag, "_originalRaycasts", true);
        for (int i = 0; i < 2; i++)
        {
            Set(drag, "_dragging", true);
            image.alpha = 0.7f;
            image.blocksRaycasts = false;
            image.transform.position = Vector3.up;
            Call(drag, "OnDisable");
            Assert.AreEqual(Vector3.right, image.transform.position);
            Assert.AreEqual(0.4f, image.alpha);
            Assert.IsTrue(image.blocksRaycasts);
        }
        Object.DestroyImmediate(image.gameObject);
        Set(drag, "_dragging", true);
        Call(drag, "OnDisable");
        Assert.IsFalse(Get<bool>(drag, "_dragging"));
    }

    [Test]
    public void TutorialRestoresHighlightAndReopensWithOneStrikeListener()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab");
        var view = Object.Instantiate(prefab, _root.transform).GetComponentInChildren<TutorialView>(true);
        var target = Child();
        view.Initialize(new RequestStatusManager(), _ => target, () => "");
        view.LoadHistory(new string[0], false);
        var frame = Get<RectTransform>(view, "_frame");
        var glow = Get<CanvasGroup>(view, "_glow");
        var arrow = Get<RectTransform>(view, "_arrow");
        var origin = (frame.localPosition, frame.sizeDelta, glow.alpha, arrow.anchoredPosition);
        var button = Get<Button>(view, "_firstStrike");
        int count = 0;
        view.StrikeRequested += () => count++;
        Call(view, "Awake");
        for (int i = 0; i < 2; i++)
        {
            Call(view, "LateUpdate");
            Call(view, "OnDisable");
            Assert.AreEqual(origin, (frame.localPosition, frame.sizeDelta, glow.alpha, arrow.anchoredPosition));
            button.onClick.Invoke();
            Assert.AreEqual(i + 1, count);
        }
        Object.DestroyImmediate(button.gameObject);
        Call(view, "OnDestroy");
    }
}
