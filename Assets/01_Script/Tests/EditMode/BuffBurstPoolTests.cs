using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class BuffBurstPoolTests
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [TestCase(0f)]
    [TestCase(0.5f)]
    [TestCase(1f)]
    public void ReuseAfterSkipClearsDelayedSoundAndDisablesSurplusParticles(float flight)
    {
        var root = new GameObject("Burst", typeof(RectTransform));
        var burst = root.AddComponent<BuffBurstView>();
        var catalog = ScriptableObject.CreateInstance<BuffVisualCatalog>();
        var clip = AudioClip.Create("Delayed", 128, 1, 44100, false);
        try
        {
            FieldInfo Field(string key) => typeof(BuffBurstView).GetField(key, Private);
            Component Child(Type type)
            {
                var child = new GameObject(type.Name, typeof(RectTransform));
                child.transform.SetParent(root.transform, false);
                return child.AddComponent(type);
            }

            Type image = Field("_icon").FieldType;
            foreach (string name in new[] { "_icon", "_frame", "_energy" })
            {
                Field(name).SetValue(burst, Child(image));
            }
            Field("_label").SetValue(burst, Child(Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro", true)));
            Array particles = Array.CreateInstance(image, 6);
            for (int i = 0; i < particles.Length; i++)
            {
                particles.SetValue(Child(image), i);
            }
            Field("_particles").SetValue(burst, particles);
            var last = (Behaviour)particles.GetValue(5);
            var item = new BuffEventDto { Type = "end", BuffId = "B07", Level = 3 };
            burst.Begin(item, catalog, null, Color.white, Vector3.zero, Vector3.one, 0.24f, null, clip);
            Assert.IsTrue(last.enabled);
            burst.Release();
            Assert.IsNull(Field("_pendingClip").GetValue(burst));
            Assert.IsFalse(last.enabled);
            // 풀이 가득 차면 지연 종료를 기다리던 항목을 획득이 바로 덮어쓴다.
            burst.Begin(item, catalog, null, Color.white, Vector3.zero, Vector3.one, 0.24f, null, clip);
            burst.Tick(0.2f);
            item = new BuffEventDto { Type = "acquire", BuffId = "B04", Level = 1 };
            burst.Begin(item, catalog, null, Color.red, Vector3.zero, Vector3.one, 0, null, null);
            Assert.IsNull(Field("_pendingClip").GetValue(burst));
            burst.Fly(0.3f, flight);
            // 레벨 테두리는 버프 고유색으로 물들지 않는다.
            object frame = Field("_frame").GetValue(burst);
            Assert.AreEqual(new Color(1, 1, 1, 1 - flight), image.GetProperty("color").GetValue(frame));
            Assert.IsTrue(burst.Acquisition);
            Assert.IsFalse(last.enabled);
            burst.Release();
            burst.Release();
            Assert.IsFalse(burst.Busy);
            item = new BuffEventDto { Type = "consume", BuffId = "B04", Level = 1 };
            burst.Begin(item, catalog, null, Color.white, Vector3.zero, Vector3.one, 0, null, null);
            Assert.IsFalse(burst.Acquisition);
            Assert.AreEqual(Vector3.one, root.transform.localScale);
            Assert.AreEqual(Vector3.zero, root.transform.position);
            Assert.IsFalse(last.enabled);
            Assert.IsTrue(((Behaviour)particles.GetValue(2)).enabled);
            burst.Tick(1);
            Assert.IsFalse(burst.Busy);
            Assert.IsFalse(root.activeSelf);
            Assert.IsFalse(((Behaviour)particles.GetValue(2)).enabled);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(clip);
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }
}
