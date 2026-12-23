using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public class TitleExitTests
{
    [Test]
    public void BrowserNoticeCannotExitOrReplaceAndRestoresConfirmation()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Title.prefab");
        var root = Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponent<TitleView>();
            view.Show(true, false);
            int exits = 0;
            int replacements = 0;
            view.ExitRequested += () => exits++;
            view.ReplaceRequested += () => replacements++;
            var dialog = root.transform.Find("Confirmation");
            var card = dialog.Find("Border/Card");
            var message = card.Find("Warning").GetComponent<TMP_Text>();
            var cancel = (RectTransform)card.Find("Cancel");
            var confirm = card.Find("Confirm").gameObject;
            var cancelButton = cancel.GetComponent<UnityEngine.UI.Button>();
            var navigation = cancelButton.navigation;
            string before = message.text;
            Vector2 position = cancel.anchoredPosition;
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Exit(RuntimePlatform platform) =>
                typeof(TitleView).GetMethod("RequestExit", Flags).Invoke(view, new object[] { platform });

            Exit(RuntimePlatform.WebGLPlayer);
            Exit(RuntimePlatform.WebGLPlayer);
            typeof(TitleView).GetMethod("Replace", Flags).Invoke(view, null);
            Assert.IsTrue(dialog.gameObject.activeSelf);
            Assert.That(message.text, Does.Contain("탭"));
            Assert.AreEqual("타이틀로", cancel.GetComponentInChildren<TMP_Text>(true).text);
            Assert.IsFalse(confirm.activeSelf);
            Assert.IsNull(cancelButton.navigation.selectOnLeft);
            Assert.IsNull(cancelButton.navigation.selectOnRight);
            Assert.IsNull(cancelButton.navigation.selectOnUp);
            Assert.IsNull(cancelButton.navigation.selectOnDown);
            Assert.AreEqual(0, replacements);
            Assert.AreEqual(0, exits);

            typeof(TitleView).GetMethod("CloseDialog", Flags).Invoke(view, null);
            Assert.IsFalse(dialog.gameObject.activeSelf);
            Assert.AreEqual(position, cancel.anchoredPosition);
            Assert.AreEqual(before, message.text);
            Assert.IsTrue(confirm.activeSelf);
            Assert.AreEqual(navigation, cancelButton.navigation);
            Exit(RuntimePlatform.WindowsPlayer);
            Assert.AreEqual(1, exits);

            var menu = root.transform.Find("Menu").GetComponent<CanvasGroup>();
            menu.blocksRaycasts = false;
            view.Show(false, false);
            Exit(RuntimePlatform.WindowsPlayer);
            Assert.AreEqual(1, exits);
            Assert.IsFalse(menu.interactable);
            menu.blocksRaycasts = true;
            view.Show(true, false);
            Assert.IsTrue(menu.interactable);

            Exit(RuntimePlatform.WebGLPlayer);
            typeof(TitleView).GetMethod("OnDisable", Flags).Invoke(view, null);
            Assert.AreEqual(before, message.text);
            Assert.IsFalse(dialog.gameObject.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
