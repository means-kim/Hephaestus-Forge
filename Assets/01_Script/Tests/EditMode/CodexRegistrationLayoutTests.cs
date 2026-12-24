using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class CodexRegistrationLayoutTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(5)]
    [TestCase(6)]
    public void RegisteredIconsAreCentered(int count)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Codex/Codex.prefab");
        var root = Object.Instantiate(prefab);
        try
        {
            var view = root.GetComponentInChildren<CodexPresentationView>(true);
            typeof(CodexPresentationView).GetMethod("CenterSlots", Private).Invoke(view, new object[] { count });
            var icons = Slots(view, "_icons").Take(count).ToArray();
            var badges = Slots(view, "_badges").Take(count).ToArray();
            Assert.AreEqual(0, icons.Average(x => x.anchoredPosition.x), 0.01f);
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(icons[i].anchoredPosition.x, badges[i].anchoredPosition.x, 0.01f);
                Assert.Less(Mathf.Abs(icons[i].anchoredPosition.x), 361);
            }
            if (count > 1)
            {
                Assert.AreEqual(144, icons[1].anchoredPosition.x - icons[0].anchoredPosition.x, 0.01f);
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void RewardTextUsesTitleAndTwoLinesAndFits()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Codex/Codex.prefab");
        var canvas = new GameObject("CodexTest", typeof(Canvas));
        try
        {
            var root = Object.Instantiate(prefab, canvas.transform, false);
            var view = root.GetComponentInChildren<CodexPresentationView>(true);
            var reward = (TMP_Text)typeof(CodexPresentationView).GetField("_reward", Private).GetValue(view);
            var growth = new CodexGrowthDto
            {
                GoldBonus = 99999,
                EtherBonus = 99,
                FreeRefreshMax = 9,
                RareBonus = 0.1234m,
                LegendaryBonus = 0.1234m,
                BuffBonus = 0.1234m
            };
            reward.text = (string)typeof(CodexPresentationView)
                .GetMethod("GetRewardText", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { growth });
            reward.ForceMeshUpdate(true, true);
            Assert.AreEqual("누적 보상", reward.GetParsedText().Split('\n')[0]);
            Assert.AreEqual(3, reward.textInfo.lineCount);
            Assert.IsFalse(reward.isTextOverflowing);
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    private static RectTransform[] Slots(CodexPresentationView view, string field)
    {
        var graphics = (Graphic[])typeof(CodexPresentationView).GetField(field, Private).GetValue(view);
        return graphics.Select(x => x.rectTransform).ToArray();
    }
}
