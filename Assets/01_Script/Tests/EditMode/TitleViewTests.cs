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
            Assert.AreSame(settings, first.FindSelectableOnDown());
            Assert.AreSame(first, settings.FindSelectableOnUp());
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
            var left = menu.Find(hasSave ? "NewGame" : "Start").GetComponent<Button>();
            Assert.AreSame(left, exit.navigation.selectOnLeft);
            Assert.That(instance.transform.Find("Confirmation").gameObject.activeSelf, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
