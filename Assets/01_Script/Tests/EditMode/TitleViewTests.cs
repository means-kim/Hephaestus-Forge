using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class TitleViewTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void ConsentBlocksLateMenuAndRestoresOnlyVisibleFirstChoice(bool hasSave)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<TitleView>();
            var menu = instance.transform.Find("Menu").GetComponent<CanvasGroup>();
            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var selection = typeof(TitleView).GetField("_selection", Flags).GetValue(view);
            var pending = selection.GetType().GetField("_pending", Flags);
            var first = menu.transform.Find(hasSave ? "Resume" : "Start").GetComponent<Button>();
            var settings = new GameObject("Settings", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            settings.transform.SetParent(instance.transform);
            view.BindAnalyticsSettings(settings);
            view.Show(hasSave, false);
            Assert.AreSame(first, pending.GetValue(selection));
            var exit = menu.transform.Find("Exit").GetComponent<Button>();
            Assert.AreSame(settings, exit.FindSelectableOnDown());
            Assert.AreSame(exit, settings.FindSelectableOnUp());
            view.SetConsentOpen(true);
            Assert.IsFalse(settings.interactable);
            Assert.IsNull(pending.GetValue(selection));
            view.Show(hasSave, false);
            Assert.IsFalse(menu.interactable);
            Assert.IsNull(pending.GetValue(selection));
            view.SetConsentOpen(false);
            Assert.IsTrue(menu.interactable);
            Assert.IsTrue(settings.interactable);
            Assert.AreSame(first, pending.GetValue(selection));

            view.SetConsentOpen(true);
            menu.blocksRaycasts = false;
            view.Show(false, false);
            view.SetConsentOpen(false);
            Assert.IsFalse(menu.interactable);
            Assert.IsFalse(settings.interactable);
            Assert.IsNull(pending.GetValue(selection));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    // 빌드에서는 타이틀이 켜지기 전에 메뉴를 먼저 표시해 게임 시작과 종료가 눌리지 않았다.
    [TestCase(true)]
    [TestCase(false)]
    public void 타이틀보다_먼저_표시한_메뉴도_시작하면_누를_수_있다(bool hasMenu)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var parent = new GameObject("Parent");
        parent.SetActive(false);
        try
        {
            var instance = Object.Instantiate(prefab, parent.transform);
            var view = instance.GetComponent<TitleView>();
            var menu = instance.transform.Find("Menu").GetComponent<CanvasGroup>();
            menu.blocksRaycasts = hasMenu;
            view.Show(false, false);
            Assert.IsFalse(menu.interactable);

            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            parent.SetActive(true);
            typeof(TitleView).GetMethod("Start", Flags).Invoke(view, null);

            // 저장을 조회하느라 숨긴 메뉴는 계속 잠겨 있어야 한다.
            Assert.AreEqual(hasMenu, menu.interactable);
            var selection = typeof(TitleView).GetField("_selection", Flags).GetValue(view);
            var pending = selection.GetType().GetField("_pending", Flags).GetValue(selection);
            Assert.AreSame(hasMenu ? menu.transform.Find("Start").GetComponent<Button>() : null, pending);
        }
        finally
        {
            Object.DestroyImmediate(parent);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void MenuMatchesSaveState(bool hasSave)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            instance.GetComponent<TitleView>().Show(hasSave, false);
            var menu = instance.transform.Find("Menu");
            Assert.That(menu.Find("Start").gameObject.activeSelf, Is.EqualTo(!hasSave));
            Assert.That(menu.Find("Resume").gameObject.activeSelf, Is.EqualTo(hasSave));
            Assert.That(menu.Find("NewGame").gameObject.activeSelf, Is.EqualTo(hasSave));
            Assert.That(menu.Find("Exit").gameObject.activeSelf, Is.True);
            var exit = menu.Find("Exit").GetComponent<Button>();
            var above = menu.Find(hasSave ? "NewGame" : "Start").GetComponent<Button>();
            Assert.AreSame(above, exit.navigation.selectOnUp);
            Assert.AreSame(exit, above.navigation.selectOnDown);
            Assert.IsNull(exit.navigation.selectOnLeft);
            CheckRows(menu, hasSave ? new[] { "Resume", "NewGame", "Exit" } : new[] { "Start", "Exit" });
            Assert.That(instance.transform.Find("Confirmation").gameObject.activeSelf, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    // 저장이 있을 때 버튼만 낮추고 글자를 그대로 두어 위 테두리에 닿은 적이 있다.
    [TestCase(false)]
    [TestCase(true)]
    public void LabelsStayInsideBrightFaceOfButtons(bool hasSave)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var canvas = new GameObject("Canvas", typeof(Canvas));
        var instance = Object.Instantiate(prefab, canvas.transform);
        try
        {
            instance.GetComponent<TitleView>().Show(hasSave, false);
            foreach (string name in hasSave ? new[] { "Resume", "NewGame", "Exit" } : new[] { "Start", "Exit" })
            {
                var button = (RectTransform)instance.transform.Find("Menu/" + name);
                var image = button.GetComponent<Image>();
                var label = button.Find("Label").GetComponent<TMPro.TMP_Text>();
                label.ForceMeshUpdate(true, true);
                // 버튼 그림은 위 5픽셀이 테두리, 아래 11픽셀이 테두리와 그림자다.
                float pixel = 100f / image.sprite.pixelsPerUnit / image.pixelsPerUnitMultiplier;
                float top = button.rect.yMax - 5f * pixel;
                float bottom = button.rect.yMin + 11f * pixel;
                for (int i = 0; i < label.textInfo.characterCount; i++)
                {
                    var letter = label.textInfo.characterInfo[i];
                    if (!letter.isVisible)
                    {
                        continue;
                    }
                    var metrics = letter.textElement.glyph.metrics;
                    float upper = label.transform.localPosition.y + letter.baseLine + metrics.horizontalBearingY * letter.scale;
                    Assert.That(upper, Is.LessThan(top), name + letter.character);
                    Assert.That(upper - metrics.height * letter.scale, Is.GreaterThan(bottom), name + letter.character);
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [TestCase(false, "Exit")]
    [TestCase(true, "NewGame")]
    public void ArrowPointsAtSelectedMenuButtonOnly(bool hasSave, string selected)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var instance = Object.Instantiate(prefab);
        try
        {
            var view = instance.GetComponent<TitleView>();
            view.Show(hasSave, false);
            var menu = instance.transform.Find("Menu");
            var arrow = (RectTransform)menu.Find("Arrow");
            var button = (RectTransform)menu.Find(selected);
            PointAt(view, button.gameObject);
            Assert.That(arrow.gameObject.activeSelf, Is.True);
            Assert.That(arrow.anchoredPosition.y, Is.EqualTo(button.anchoredPosition.y));
            Assert.That(arrow.anchoredPosition.x + arrow.rect.width / 2f, Is.LessThanOrEqualTo(-button.rect.width / 2f));
            PointAt(view, menu.Find("AudioSettings/Music").gameObject);
            Assert.That(arrow.gameObject.activeSelf, Is.False);
            PointAt(view, null);
            Assert.That(arrow.gameObject.activeSelf, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }

    private static void PointAt(TitleView view, GameObject selected)
    {
        typeof(TitleView).GetMethod("PointAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(view, new object[] { selected });
    }

    // 버튼은 가운데에 위에서 아래로 놓이고 서로 겹치거나 화면 아래로 나가지 않는다.
    private static void CheckRows(Transform menu, string[] names)
    {
        float bottom = float.MaxValue;
        foreach (string name in names)
        {
            var row = (RectTransform)menu.Find(name);
            Assert.That(row.anchoredPosition.x, Is.Zero, name);
            Assert.That(row.anchoredPosition.y + row.rect.height / 2f, Is.LessThan(bottom), name);
            bottom = row.anchoredPosition.y - row.rect.height / 2f;
        }
        Assert.That(bottom, Is.Positive);
    }
}
