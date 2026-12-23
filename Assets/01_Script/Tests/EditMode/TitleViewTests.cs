using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class TitleViewTests
{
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
