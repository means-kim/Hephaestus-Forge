using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// 최종 강화 버튼의 반응, 반복 음악 길이, 초심 탄생 연출의 중심을 실제 프리팹으로 확인한다.
public class FinalForgeFeedbackTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Assets/02_Prefab/GameFlow/";
    private GameObject _root;

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    [Test]
    public void FinalMusicIsLongEnoughToLoop()
    {
        Load("FinalChallenge");
        var view = _root.GetComponentInChildren<FinalChallengeView>(true);
        var music = (AudioSource)Field(view, "_music");
        Assert.IsTrue(music.loop);
        Assert.GreaterOrEqual(music.clip.length, 8);
    }

    [Test]
    public void HoldShrinksButtonButKeepsPressArea()
    {
        Load("FinalChallenge");
        var feedback = _root.GetComponentInChildren<HoldButtonFeedback>(true);
        var hold = feedback.GetComponent<HoldButtonView>();
        foreach (string field in new[] { "_hold", "_image", "_press", "_hoverSound" })
        {
            Assert.IsTrue((Object)Field(feedback, field) != null, field);
        }
        typeof(HoldButtonView).GetField("_keyboard", Private).SetValue(hold, true);
        Advance(feedback);
        Assert.AreEqual(0.94f, feedback.transform.localScale.x, 0.001f);
        CheckPressArea(feedback);

        typeof(HoldButtonView).GetField("_keyboard", Private).SetValue(hold, false);
        Advance(feedback);
        Assert.AreEqual(1, feedback.transform.localScale.x, 0.001f);
        CheckPressArea(feedback);
    }

    [TestCase(1f)]
    [TestCase(2.5f)]
    [TestCase(3.25f)]
    public void BirthFlameSharesCenterWithRing(float time)
    {
        Load("Ending");
        var birth = _root.GetComponentInChildren<EndingBirthView>(true);
        birth.Begin();
        birth.Draw(time);
        var parts = birth.GetComponentsInChildren<Transform>(true);
        Vector3 ring = parts.Single(x => x.name == "Ring" && x.parent.name == "Myth").position;
        Vector3 aura = parts.Single(x => x.name == "Aura").position;
        Assert.Less(Vector3.Distance(ring, aura), 0.01f);
        birth.StopAudio();
    }

    private void Load(string prefab) =>
        _root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + prefab + ".prefab"));

    private static void Advance(HoldButtonFeedback feedback) =>
        typeof(HoldButtonFeedback).GetMethod("Advance", Private).Invoke(feedback, new object[] { 1f });

    // EditMode 어셈블리에는 uGUI 직접 참조가 없어 이미지 값은 리플렉션으로 읽는다.
    private static void CheckPressArea(HoldButtonFeedback feedback)
    {
        object image = Field(feedback, "_image");
        var padding = (Vector4)image.GetType().GetProperty("raycastPadding").GetValue(image);
        float width = ((RectTransform)feedback.transform).rect.width;
        float pressed = (width - padding.x - padding.z) * feedback.transform.localScale.x;
        Assert.AreEqual(width, pressed, 0.01f);
    }

    private static object Field(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
}
