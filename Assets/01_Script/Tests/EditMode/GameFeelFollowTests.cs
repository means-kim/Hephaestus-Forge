using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class GameFeelFollowTests
{
    [Test]
    public void 확대와_흔들림을_따라가고_끝나면_원래대로_돌아온다()
    {
        var canvas = new GameObject("Canvas", typeof(RectTransform));
        var frame = (RectTransform)new GameObject("Frame", typeof(RectTransform)).transform;
        frame.SetParent(canvas.transform, false);
        var equipment = new GameObject("Equipment");
        equipment.transform.position = new Vector3(0, -2, 1);
        equipment.transform.localScale = Vector3.one * 2;
        try
        {
            var follow = equipment.AddComponent<GameFeelFollowView>();
            var fields = new SerializedObject(follow);
            fields.FindProperty("_frame").objectReferenceValue = frame;
            fields.ApplyModifiedPropertiesWithoutUndo();
            Call(follow, "Awake");

            frame.localScale = Vector3.one * 1.5f;
            frame.localPosition = new Vector3(0.5f, 0.25f, 0);
            Call(follow, "LateUpdate");
            Assert.That(equipment.transform.position, Is.EqualTo(new Vector3(0.5f, -2.75f, 1)));
            Assert.That(equipment.transform.localScale, Is.EqualTo(Vector3.one * 3));

            frame.localScale = Vector3.one;
            frame.localPosition = Vector3.zero;
            Call(follow, "LateUpdate");
            Assert.That(equipment.transform.position, Is.EqualTo(new Vector3(0, -2, 1)));
            Assert.That(equipment.transform.localScale, Is.EqualTo(Vector3.one * 2));

            equipment.transform.localScale = Vector3.zero;
            Call(follow, "LateUpdate");
            Assert.That(equipment.transform.localScale, Is.EqualTo(Vector3.zero), "파괴 연출이 숨긴 장비는 되살리지 않는다.");
        }
        finally
        {
            Object.DestroyImmediate(equipment);
            Object.DestroyImmediate(canvas);
        }
    }

    private static void Call(GameFeelFollowView target, string method)
    {
        typeof(GameFeelFollowView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
