#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 메뉴에서 명시적으로 실행할 때만 저장한다. 씬 전용 화면은 별도 검사만 한다.
public static class GameFeelArtAssignment
{
    public const string CatalogPath = "Assets/07_Data/GameFeelArtCatalog.asset";
    private const string CatalogField = "_gameFeelArt";
    private const string Menu = "Tools/Hephaestus Forge/Game Feel Art/";
    private const string ButtonPath = "Assets/03_Sprite/UI/Common/UI06_Enhance.png";

    private static readonly (string File, Type View, int Count)[] Targets =
    {
        ("Buff/BuffEffects", typeof(BuffDestructionView), 1),
        ("GameFlow/FinalChallenge", typeof(FinalChallengeView), 1),
        ("GameFlow/FinalChallenge", typeof(FinalImpactView), 1),
        ("GameFlow/ForgeStage", typeof(ForgeStageView), 1),
        ("GameFlow/GameOver", typeof(GameOverView), 1),
        ("Relic/RelicBar", typeof(RelicEffectView), 5),
        ("Relic/RelicBar", typeof(SynergyTriggerEffectView), 2),
        ("Shop/Shop", typeof(ShopCardView), 3),
        ("Codex/Codex", typeof(CodexView), 1),
        ("Codex/Codex", typeof(CodexPresentationView), 1)
    };

    private static readonly Type[] SceneViews =
    {
        typeof(HammerView), typeof(EnhanceResultEffectView), typeof(EvolutionEffectView), typeof(SellEffectView),
        typeof(GameFeelView)
    };

    public static GameFeelArtCatalog.Entry[] ReadSources()
    {
        var entries = new List<GameFeelArtCatalog.Entry>();
        var errors = new List<string>();
        foreach (var source in GameFeelArtSource.Approved)
        {
            try
            {
                entries.Add(source.Read());
            }
            catch (InvalidDataException error)
            {
                errors.Add(error.Message);
            }
        }
        RequireValid(errors);
        return entries.ToArray();
    }

    [MenuItem(Menu + "1 Check Sources and Fields")]
    private static void CheckSources()
    {
        var entries = ReadSources();
        Debug.Log($"승인 그림 {entries.Length}종, 시트 {entries.Where(e => e.Clip != null).Sum(e => e.Frames.Length)}칸");
        CheckTargets(AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>(CatalogPath), entries);
        Debug.Log("프리팹 필드 확인 완료");
    }

    private static void CheckTargets(GameFeelArtCatalog catalog, GameFeelArtCatalog.Entry[] entries, bool initial = false)
    {
        var errors = new List<string>();
        VisitPrefabs(catalog, entries.Single(e => e.Id == "UI25").Frames[0], Mode.Preflight, errors, initial);
        RequireValid(errors);
    }

    [MenuItem(Menu + "2 Assign Approved Art")]
    private static void Assign() => AssignArt(false);

    // 화면 담당자의 필드가 모두 합쳐지기 전에는 이미 있는 두 화면만 지정한다.
    [MenuItem(Menu + "Assign Catalog and UI25 and R17 Only")]
    private static void AssignInitial() => AssignArt(true);

    private static void AssignArt(bool initial)
    {
        if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("컴파일과 플레이를 먼저 끝내세요.");
        }
        if (EditorApplication.isUpdating || UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            throw new InvalidOperationException("임포트와 프리팹 편집을 먼저 끝내세요.");
        }
        var entries = ReadSources();
        var catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>(CatalogPath);
        if (catalog == null && File.Exists(CatalogPath))
        {
            throw new IOException("다른 에셋이 있는 경로 — " + CatalogPath);
        }
        if (catalog != null && EditorUtility.IsDirty(catalog))
        {
            throw new InvalidOperationException("저장하지 않은 카탈로그 변경을 확인하세요.");
        }
        var button = entries.Single(e => e.Id == "UI25").Frames[0];
        CheckTargets(catalog, entries, initial);

        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<GameFeelArtCatalog>();
            catalog.SetEntries(entries);
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        else if (CatalogErrors(catalog, entries).Any())
        {
            Undo.RecordObject(catalog, "Assign Approved Art");
            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
        var errors = new List<string>();
        VisitPrefabs(catalog, button, Mode.Write, errors, initial);
        RequireValid(errors);
        RequireValid(AssignedErrors(initial));
        Debug.Log(initial ? $"그림 {entries.Length}종과 UI25·R17 지정 완료. 나머지 화면은 전체 할당이 필요합니다."
            : $"그림 {entries.Length}종과 프리팹 {Targets.Select(t => t.File).Distinct().Count()}개 확인 완료. GameScene은 별도로 연결하고 검사하세요.");
    }

    private enum Mode { Preflight, Write, Verify }

    private static void VisitPrefabs(GameFeelArtCatalog catalog, Sprite button, Mode mode, List<string> errors, bool initial)
    {
        var targets = initial ? Targets.Where(t => t.View == typeof(RelicEffectView) || t.View == typeof(FinalChallengeView)) : Targets;
        foreach (var group in targets.GroupBy(t => t.File))
        {
            string path = "Assets/02_Prefab/" + group.Key + ".prefab";
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null)
            {
                errors.Add(path + " 누락. 생성 절차는 Tools/Prefab/README.md 참조");
                continue;
            }
            bool write = mode == Mode.Write;
            if (write)
            {
                root = PrefabUtility.LoadPrefabContents(path);
            }
            try
            {
                bool changed = false;
                int before = errors.Count;
                foreach (var target in group)
                {
                    var views = root.GetComponentsInChildren(target.View, true);
                    if (views.Length != target.Count)
                    {
                        errors.Add($"{path} {target.View.Name} {views.Length}/{target.Count}");
                        continue;
                    }
                    foreach (var view in views)
                    {
                        string label = $"{path} {view.name} {target.View.Name}";
                        changed |= view is FinalChallengeView final
                            ? BindButton(final, button, mode, errors, label)
                            : BindCatalog(view, catalog, mode, errors, label);
                    }
                }
                if (changed && errors.Count == before)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                    if (!saved)
                    {
                        throw new IOException(path + " 저장 실패");
                    }
                }
            }
            finally
            {
                if (write)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }
    }

    private static bool BindCatalog(Component owner, GameFeelArtCatalog catalog, Mode mode, List<string> errors, string label)
    {
        using var serialized = new SerializedObject(owner);
        var field = serialized.FindProperty(CatalogField);
        var type = owner.GetType().GetField(CatalogField, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (field == null || type?.FieldType != typeof(GameFeelArtCatalog))
        {
            errors.Add(label + "." + CatalogField + " 필드 필요");
            return false;
        }
        if (catalog != null && field.objectReferenceValue == catalog)
        {
            return false;
        }
        if (mode == Mode.Verify || field.objectReferenceValue != null)
        {
            errors.Add(label + "." + CatalogField + " 누락 또는 다른 카탈로그");
            return false;
        }
        if (mode != Mode.Write)
        {
            return false;
        }
        PrefabFields.Wire(owner, (CatalogField, catalog));
        return true;
    }

    // BuildScreens의 Hold 배경만 교체한다. 입력이나 진행 게이지의 그림은 건드리지 않는다.
    private static bool BindButton(FinalChallengeView view, Sprite button, Mode mode, List<string> errors, string label)
    {
        using var serialized = new SerializedObject(view);
        var hold = serialized.FindProperty("_hold")?.objectReferenceValue as HoldButtonView;
        var image = hold != null ? hold.GetComponent<Image>() : null;
        var field = serialized.FindProperty("_challengeButton");
        if (image == null || field == null)
        {
            errors.Add(label + " Hold 배경 또는 _challengeButton 누락");
            return false;
        }
        if (image.sprite == button && field.objectReferenceValue == image)
        {
            return false;
        }
        bool other = field.objectReferenceValue != null && field.objectReferenceValue != image;
        bool replaceable = image.sprite == null || image.sprite == button;
        replaceable = replaceable || AssetDatabase.GetAssetPath(image.sprite) == ButtonPath;
        if (other || !replaceable)
        {
            errors.Add(label + " 기존 버튼 참조 확인 필요");
            return false;
        }
        if (mode == Mode.Verify)
        {
            errors.Add(label + " _challengeButton 또는 UI25 누락");
        }
        if (mode != Mode.Write)
        {
            return false;
        }
        image.sprite = button;
        image.type = Image.Type.Simple;
        PrefabFields.Wire(view, ("_challengeButton", image));
        return true;
    }

    public static IEnumerable<string> CatalogErrors(GameFeelArtCatalog catalog, GameFeelArtCatalog.Entry[] expected)
    {
        if (catalog == null)
        {
            yield return CatalogPath + " 누락";
            yield break;
        }
        if (catalog.Count != expected.Length)
        {
            yield return "승인 목록과 카탈로그 항목 수가 다릅니다.";
        }
        foreach (var source in expected)
        {
            var entry = catalog.Find(source.Id);
            if (entry?.Frames == null || !entry.Frames.SequenceEqual(source.Frames))
            {
                yield return source.Id + " 그림 누락 또는 순서 오류";
            }
            if (entry?.Clip != source.Clip)
            {
                yield return source.Id + " 클립 참조 오류";
            }
        }
    }

    public static List<string> AssignedErrors(bool initial = false)
    {
        var sources = ReadSources();
        var catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>(CatalogPath);
        var errors = CatalogErrors(catalog, sources).ToList();
        VisitPrefabs(catalog, sources.Single(e => e.Id == "UI25").Frames[0], Mode.Verify, errors, initial);
        return errors;
    }

    [MenuItem(Menu + "3 Check Assigned Art")]
    private static void CheckAssigned()
    {
        RequireValid(AssignedErrors());
        Debug.Log("승인 카탈로그와 프리팹 참조 확인 완료");
    }

    [MenuItem(Menu + "4 Check Loaded GameScene")]
    private static void CheckScene()
    {
        var scene = SceneManager.GetSceneByPath("Assets/00_Scenes/GameScene.unity");
        if (!scene.isLoaded)
        {
            throw new InvalidOperationException("GameScene을 연 상태에서 검사하세요.");
        }
        var catalog = AssetDatabase.LoadAssetAtPath<GameFeelArtCatalog>(CatalogPath);
        var errors = AssignedErrors();
        var roots = scene.GetRootGameObjects();
        var installers = roots.SelectMany(root => root.GetComponentsInChildren<GameInstaller>(true)).ToArray();
        if (installers.Length != 1)
        {
            errors.Add($"GameInstaller {installers.Length}/1");
        }
        foreach (var type in SceneViews)
        {
            var views = roots.SelectMany(root => root.GetComponentsInChildren(type, true)).ToArray();
            if (views.Length != 1)
            {
                errors.Add($"GameScene {type.Name} {views.Length}/1");
            }
            foreach (var view in views)
            {
                BindCatalog(view, catalog, Mode.Verify, errors, "GameScene " + type.Name);
                if (view is GameFeelView && installers.Length == 1)
                {
                    using var installer = new SerializedObject(installers[0]);
                    if (installer.FindProperty("_gameFeelView")?.objectReferenceValue != view)
                    {
                        errors.Add("GameInstaller._gameFeelView 연결 필요");
                    }
                }
            }
        }
        RequireValid(errors);
        Debug.Log("GameScene 전용 화면의 그림 참조 확인 완료");
    }

    private static void RequireValid(List<string> errors)
    {
        if (errors.Count > 0)
        {
            throw new InvalidDataException(string.Join("\n", errors));
        }
    }
}
#endif
