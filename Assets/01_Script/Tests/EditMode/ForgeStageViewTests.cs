using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class ForgeStageViewTests
{
    [Test]
    public void ShowStageSelectsEachBackgroundAndRejectsInvalidStage()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/ForgeStage.prefab");
        GameObject instance = Object.Instantiate(prefab);
        try
        {
            ForgeStageView view = instance.GetComponent<ForgeStageView>();
            SerializedObject fields = new SerializedObject(view);
            Object background = fields.FindProperty("_background").objectReferenceValue;
            Assert.That(fields.FindProperty("_hammer").objectReferenceValue, Is.Not.Null);
            for (int stage = 1; stage <= 8; stage++)
            {
                view.ShowStage(stage);
                Object sprite = new SerializedObject(background).FindProperty("m_Sprite").objectReferenceValue;
                Assert.That(sprite.name, Does.StartWith($"BG{stage:00}_"));
            }

            Assert.Throws<System.ArgumentOutOfRangeException>(() => view.ShowStage(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => view.ShowStage(9));
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }
    }
}
