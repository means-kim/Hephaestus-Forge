using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ContentArtTests
{
    private const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
    private GameObject _root;
    private GameFeelArtCatalog _catalog;

    [SetUp]
    public void SetUp()
    {
        _catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>("Assets/07_Data/GameFeelArtCatalog.asset");
        _root = new GameObject("Content", typeof(RectTransform));
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    private static void Set(object view, string name, object value) =>
        view.GetType().GetField(name, Fields).SetValue(view, value);

    private static object Call(object view, string name, params object[] args) =>
        view.GetType().GetMethod(name, Fields).Invoke(view, args);

    [Test]
    public void OnlyFreshCardsFlipAndReuseApprovedBack()
    {
        var effects = _root.AddComponent<ShopEffectView>();
        var cards = new ShopCardView[3];
        for (int i = 0; i < cards.Length; i++)
        {
            var node = new GameObject("Card", typeof(RectTransform));
            node.transform.SetParent(_root.transform, false);
            cards[i] = node.AddComponent<ShopCardView>();
        }
        Call(effects, "BindCards", new object[] { cards, _root.transform, null });
        Assert.IsNull(_root.GetComponent<ShopFlipView>());
        foreach (var card in cards)
        {
            Set(card, "_gameFeelArt", _catalog);
        }
        Call(effects, "BindCards", new object[] { cards, _root.transform, null });
        var result = new ShopResponseDto();
        ShopRefreshSummary.CountFresh(result, new[]
        {
            new ShopSlotDto { SlotIndex = 0, IsNewSlot = true },
            new ShopSlotDto { SlotIndex = 1, IsNewSlot = true, IsLocked = true },
            new ShopSlotDto { SlotIndex = 2, IsNewSlot = true }
        }, new RelicDto[0]);
        var flip = _root.GetComponent<ShopFlipView>();
        var back = cards[0].GetComponentInChildren<Image>();
        for (int i = 0; i < 2; i++)
        {
            flip.Begin(result.RefreshOrder, i == 0);
            flip.Draw(0.2f);
            Assert.IsTrue(back.enabled);
            Assert.AreSame(_catalog.Find("UI28").Frames[0], back.sprite);
            Assert.Less(cards[0].transform.localScale.x, 1);
            Assert.IsFalse(cards[1].GetComponentInChildren<Image>().enabled);
            Assert.AreEqual(Vector3.one, cards[1].transform.localScale);
            flip.Stop();
            Assert.AreEqual(Vector3.one, cards[0].transform.localScale);
            Assert.IsFalse(back.enabled);
        }
        Assert.AreEqual(3, _root.GetComponentsInChildren<Image>().Length);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void BookAndCompletionUseOnlyAssignedArt(bool separateCanvas)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Codex/Codex.prefab");
        _root.SetActive(separateCanvas);
        var instance = Object.Instantiate(prefab, _root.transform);
        var book = instance.GetComponentInChildren<CodexView>(true);
        var presentation = instance.GetComponentInChildren<CodexPresentationView>(true);
        if (separateCanvas)
        {
            _root.AddComponent<Canvas>();
            var body = (GameObject)typeof(CodexView).GetField("_book", Fields).GetValue(book);
            // 독립 정렬은 상위 Canvas까지 활성화된 상태에서 설정한다.
            instance.SetActive(true);
            body.SetActive(true);
            presentation.gameObject.SetActive(true);
            var canvas = body.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 2;
            Assert.IsTrue(canvas.overrideSorting, "Book");
            var completion = presentation.gameObject.AddComponent<Canvas>();
            completion.overrideSorting = true;
            completion.sortingOrder = 20;
            Assert.IsTrue(completion.overrideSorting, "Presentation");
        }
        foreach (var view in new MonoBehaviour[] { book, presentation })
        {
            Set(view, "_gameFeelArt", null);
            Call(view, "BindArt");
            Set(view, "_gameFeelArt", _catalog);
            Call(view, "BindArt");
            var cover = (GameObject)view.GetType().GetField("_goldCover", Fields).GetValue(view);
            Assert.AreSame(_catalog.Find("UI30").Frames[0], cover.GetComponent<Image>().sprite);
        }
        var overlay = book.transform.Find("SS17").GetComponent<Image>();
        Assert.IsFalse(overlay.raycastTarget);
        var motionCanvas = overlay.GetComponent<Canvas>();
        if (separateCanvas)
        {
            Assert.IsNotNull(motionCanvas, "SS17");
            Assert.IsTrue(motionCanvas.overrideSorting);
            Assert.AreEqual(3, motionCanvas.sortingOrder);
            Assert.Less(motionCanvas.sortingOrder, presentation.GetComponent<Canvas>().sortingOrder);
            Assert.IsNull(overlay.GetComponent<GraphicRaycaster>());
        }
        else
        {
            Assert.IsNull(motionCanvas);
        }
        var motion = overlay.GetComponent<CodexPageEffectsView>();
        Assert.AreSame(_catalog.Find("SS17").Frames, typeof(CodexPageEffectsView).GetField("_bookFrames", Fields).GetValue(motion));
        var page = (CodexPageEffectsView)typeof(CodexView).GetField("_effects", Fields).GetValue(book);
        Assert.AreSame(motion, typeof(CodexPageEffectsView).GetProperty("Opening", Fields).GetValue(page));
        var sprite = (Sprite)typeof(CodexView).GetProperty("GaugeSprite", Fields).GetValue(book);
        Assert.IsNotNull(sprite);
        Call(book, "BindProgress");
        var progress = (System.Array)typeof(CodexView).GetField("_tabProgress", Fields).GetValue(book);
        Assert.AreEqual(4, progress.Length);
        var selected = progress.GetValue(2);
        selected.GetType().GetMethod("Show").Invoke(selected, new object[] { 50 });
        var tabs = (TMPro.TMP_Text[])typeof(CodexView).GetField("_tabs", Fields).GetValue(book);
        var fill = tabs[2].transform.Find("ProgressFill").GetComponent<Image>();
        Assert.AreEqual(0.5f, fill.fillAmount);
        Assert.IsFalse(fill.raycastTarget);
        Call(presentation, "BindGauge", sprite);
        var gauge = (Image)typeof(CodexPresentationView).GetField("_gauge", Fields).GetValue(presentation);
        Call(presentation, "BindGauge", sprite);
        Assert.AreSame(gauge, typeof(CodexPresentationView).GetField("_gauge", Fields).GetValue(presentation));
        Assert.IsFalse(gauge.enabled);
        var item = new CodexPresentation { Categories = new[] { "relic" }, Complete = true };
        Call(presentation, "DrawCompletion", item, 0.5f);
        Assert.IsTrue(gauge.enabled);
        Assert.AreEqual(0.5f, gauge.fillAmount);
        var laurel = (GameObject)typeof(CodexPresentationView).GetField("_laurel", Fields).GetValue(presentation);
        Assert.IsFalse(laurel.activeSelf);
        Call(presentation, "DrawCompletion", item, 1f);
        var wax = (Image)typeof(CodexPresentationView).GetField("_wax", Fields).GetValue(presentation);
        Assert.AreSame(_catalog.Find("SS20").Frames[0], wax.sprite);
        Call(presentation, "DrawCompletion", item, 3f);
        Assert.IsFalse(wax.enabled);
        foreach (string field in new[] { "_stamp", "_laurel", "_emblem" })
        {
            var mark = (GameObject)typeof(CodexPresentationView).GetField(field, Fields).GetValue(presentation);
            Assert.IsTrue(mark.activeSelf);
            string id = field switch { "_stamp" => "UI29", "_laurel" => "UI27", _ => "UI31" };
            Assert.AreSame(_catalog.Find(id).Frames[0], mark.GetComponent<Image>().sprite);
        }
    }
}
