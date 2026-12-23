using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class ContentEventTests
{
    [Test]
    public void CardClickPublishesIdButRestoringSelectionDoesNot()
    {
        var root = new GameObject("Codex", typeof(RectTransform));
        root.SetActive(false);
        try
        {
            var view = root.AddComponent<CodexView>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            void Set(string name, object value) => typeof(CodexView).GetField(name, flags).SetValue(view, value);
            var button = root.AddComponent<Button>();
            Set("_book", root);
            Set("_cover", root);
            Set("_cards", new[] { button });
            Set("_detail", root.AddComponent<TextMeshProUGUI>());
            var card = CodexCard.Create(new CodexItemDto { ContentId = "R20", Category = "relic" }, null, default);
            Set("_page", new CodexPage { Cards = new[] { card } });
            var status = new RequestStatusManager();
            var buffs = new BuffManager(status, new BuffTimer(() => 0));
            var manager = new CodexManager(null, null, buffs, status, null);
            manager.Resume(new CodexStateDto
            {
                Entries = System.Array.Empty<CodexEntryDto>(),
                Growth = new CodexGrowthDto { Target = 55 }
            });
            var open = new OpenCodexUseCase(manager);
            view.Bind(open, null, null, null);
            Assert.IsTrue(open.ExecuteAsync().GetAwaiter().GetResult());
            var events = new List<string>();
            view.ContentSelected += events.Add;
            open.SyncPause(true, false);
            button.onClick.Invoke();
            Assert.IsEmpty(events);
            open.SyncPause(false, true);
            button.onClick.Invoke();
            var select = typeof(CodexView).GetMethod("Select", flags);
            select.Invoke(view, new object[] { 0, false });
            select.Invoke(view, new object[] { -1, true });
            Set("_showingCover", true);
            button.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "R20" }, events);
            open.Close();
            Assert.IsFalse(status.IsInputLocked);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void HelpOnlyNotifiesOnAcceptedOpen()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/Tutorial.prefab"));
        try
        {
            var view = root.GetComponentInChildren<TutorialView>(true);
            var status = new RequestStatusManager();
            view.Initialize(status, _ => null, () => "");
            int opened = 0;
            view.HelpOpened += () => opened++;
            view.ShowHelp("T02");
            view.LoadHistory(new string[0], false);
            view.ShowHelp("T02");
            view.FirstSucceeded();
            using (status.LockInput())
            {
                view.ShowHelp("T02");
            }
            view.ShowHelp("invalid");
            Assert.AreEqual(0, opened);
            view.ShowHelp("T02");
            view.ShowHelp("T02");
            Assert.AreEqual(1, opened);
            typeof(TutorialView).GetMethod("Next", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            view.ShowHelp("T02");
            Assert.AreEqual(2, opened);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
