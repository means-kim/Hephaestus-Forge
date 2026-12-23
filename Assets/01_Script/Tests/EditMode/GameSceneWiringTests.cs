using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameSceneWiringTests
{
    // 프리팹을 배치하면 여기에서 지운다.
    private static readonly HashSet<string> NotPlaced = new()
    {
        "_runResultBinder", "_runResultView", "_endingBinder", "_endingView", "_tutorialBinder", "_tutorialView",
        "_pauseRunBinder", "_forgeMusicBinder", "_finalChallengeBinder", "_finalImpactView", "_saveScreenView", "_gameFeelView", "_shopBinder", "_storageBinder",
        "_storageSlotBarView", "_codexBinder", "_codexView"
    };

    private Scene _scene;
    private SerializedObject _installer;

    [OneTimeSetUp]
    public void OpenScene()
    {
        _scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        _installer = new SerializedObject(Find<GameInstaller>());
    }

    [OneTimeTearDown]
    public void CloseScene()
    {
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [Test]
    public void 배치한_화면은_모두_설치_스크립트에_연결되어_있다()
    {
        var missing = new List<string>();
        SerializedProperty property = _installer.GetIterator();
        while (property.NextVisible(true))
        {
            bool isEmpty = property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null;
            if (isEmpty && !NotPlaced.Contains(property.name))
            {
                missing.Add(property.propertyPath);
            }
        }

        Assert.That(missing, Is.Empty);
    }

    [Test]
    public void 강화_입력은_버프_연출과_연결되어_있다()
    {
        var input = new SerializedObject(Find<EnhanceInputView>());
        Assert.That(input.FindProperty("_buffEffect").objectReferenceValue, Is.EqualTo(Find<BuffEffectView>()));
    }

    [TestCase("EQ-001")]
    [TestCase("EQ-020")]
    [TestCase("R20")]
    [TestCase("S06")]
    [TestCase("B08")]
    public void 콘텐츠_ID로_아이콘을_찾는다(string contentId)
    {
        var icons = (ContentIcons)typeof(GameInstaller)
            .GetField("_contentIcons", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .GetValue(_installer.targetObject);
        Assert.That(icons.GetContent(contentId) != null, Is.True);
    }

    private T Find<T>() where T : Component
    {
        return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
    }
}
