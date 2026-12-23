using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public class ScreenAudioAssignmentTests
{
    [Test]
    public void TargetSlotsAreUniqueAndUseExistingClips()
    {
        var bindings = ScreenAudioPlan.Bindings.ToArray();
        Assert.AreEqual(48, bindings.Length);
        CollectionAssert.AllItemsAreUnique(bindings.Select(b => b.ClipPath).ToArray());
        CollectionAssert.AllItemsAreUnique(bindings.Select(b => (b.Path, b.Owner, b.Field, b.Index)).ToArray());
        foreach (var path in bindings.Select(b => b.Path).Distinct())
        {
            Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath(path), path);
        }
        var clips = ScreenAudioPlan.SceneBindings.Concat(bindings).Select(b => b.ClipPath);
        foreach (string path in clips.Distinct())
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<AudioClip>(path), path);
        }
    }

    [Test]
    public void ForgeMusicHasEightOrderedLayersAndNoUnscheduledTracks()
    {
        var layers = ScreenAudioPlan.Bindings.Where(b => b.Field == "_layers").OrderBy(b => b.Index).ToArray();
        CollectionAssert.AreEqual(Enumerable.Range(0, ForgeMusicMix.LayerCount), layers.Select(b => b.Index));
        CollectionAssert.AreEqual(new[]
        {
            "MU02_01_Lyre", "MU02_02_Bass", "MU02_03_Pulse", "MU02_04_String",
            "MU02_05_Depth", "MU02_06_Variation", "MU03_01_Brass", "MU03_02_Choir"
        }, layers.Select(b => Path.GetFileNameWithoutExtension(b.ClipPath)));
        foreach (var layer in layers)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(layer.ClipPath);
            Assert.AreEqual(60f, clip.length, 0.01f, layer.ClipPath);
        }
    }

    [Test]
    public void MusicSlotRequiresItsOwnClipAndManualStart([NUnit.Framework.Range(1, 7)] int index)
    {
        var layers = ScreenAudioPlan.Bindings.Where(b => b.Field == "_layers").OrderBy(b => b.Index).ToArray();
        var original = AssetDatabase.LoadAssetAtPath<GameObject>(layers[0].Path);
        var root = Object.Instantiate(original);
        try
        {
            var view = root.GetComponentInChildren<ForgeMusicView>(true);
            using var data = new SerializedObject(view);
            var slots = data.FindProperty("_layers");
            var first = slots.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.IsNotNull(first);
            Assert.IsEmpty(layers[0].Errors(view, true));

            var layer = layers[index];
            var slot = slots.GetArrayElementAtIndex(index);
            slot.objectReferenceValue = null;
            data.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsEmpty(layer.Errors(view, false));
            StringAssert.Contains($"_layers[{index}]", layer.Errors(view, true).Single());

            slot.objectReferenceValue = first;
            data.ApplyModifiedPropertiesWithoutUndo();
            StringAssert.Contains(layer.ClipPath, layer.Errors(view, false).Single());

            var source = view.gameObject.AddComponent<AudioSource>();
            source.loop = true;
            source.playOnAwake = false;
            slot.objectReferenceValue = source;
            data.ApplyModifiedPropertiesWithoutUndo();
            StringAssert.Contains(layer.ClipPath, layer.Errors(view, true).Single());
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(layer.ClipPath);
            Assert.IsEmpty(layer.Errors(view, true));
            source.playOnAwake = true;
            StringAssert.Contains("Play On Awake", layer.Errors(view, true).Single());
            source.playOnAwake = false;
            source.loop = false;
            StringAssert.Contains($"_layers[{index}]", layer.Errors(view, true).Single());
            Assert.IsEmpty(layers[0].Errors(view, true));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void GoldSourceChecksDetectMissingWrongAndAutoplayWithoutModifyingTheObject()
    {
        var binding = ScreenAudioPlan.Bindings.Single(b => b.Owner == typeof(CurrencyNoticeView));
        var root = new GameObject("Gold QA");
        try
        {
            var view = root.AddComponent<CurrencyNoticeView>();
            Assert.IsEmpty(binding.Errors(view, false));
            StringAssert.Contains("_goldGainSound", binding.Errors(view, true).Single());
            Assert.IsNull(root.GetComponent<AudioSource>());
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            PrefabFields.Wire(view, ("_goldGainSound", source));
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/05_Audio/SFX/UI/SE12_Click.wav");
            Assert.IsNotEmpty(binding.Errors(view, false));
            Assert.AreEqual("SE12_Click", source.clip.name);
            source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(binding.ClipPath);
            source.playOnAwake = true;
            Assert.IsNotEmpty(binding.Errors(view, true));
            source.playOnAwake = false;
            Assert.IsEmpty(binding.Errors(view, true));
            source.loop = true;
            Assert.IsNotEmpty(binding.Errors(view, true));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void IncorrectFieldAndSourceFileAreReportedBeforeAssignment()
    {
        var root = new GameObject("Audio QA");
        try
        {
            var view = root.AddComponent<CurrencyNoticeView>();
            foreach (string name in new[] { "_noticeText", "_missing" })
            {
                var invalid = new AudioBinding("QA", typeof(CurrencyNoticeView), name, "SFX/Economy/SE16_Gold");
                StringAssert.Contains(name, invalid.Errors(view, false).Single());
            }
            var absent = new AudioBinding("QA", typeof(CurrencyNoticeView), "_goldGainSound", "Missing", source: true);
            StringAssert.Contains("Missing.wav", absent.Errors(view, false).Single());
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // 통합 담당자가 할당 후 명시적으로 선택한다. 저장된 에셋과 미리보기 씬만 읽는다.
    [Test, Explicit("Assign Screen Audio와 씬 전용 필드 연결 후 실행")]
    public void AllScreenAudioReferencesMatch()
    {
        var errors = ScreenAudioAssignment.AssignedErrors();
        var scene = EditorSceneManager.OpenPreviewScene("Assets/00_Scenes/GameScene.unity");
        try
        {
            errors.AddRange(ScreenAudioAssignment.SceneErrors(scene));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
        Assert.IsEmpty(errors, string.Join("\n", errors));
        var music = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/GameFlow/ForgeMusic.prefab");
        Assert.AreEqual(ForgeMusicMix.LayerCount, music.GetComponentsInChildren<AudioSource>(true).Length);
    }
}
