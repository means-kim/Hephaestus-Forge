#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 명시적인 할당 명령만 에셋을 저장한다. 씬은 별도로 열린 상태에서 읽기만 한다.
public static class ScreenAudioAssignment
{
    private const string Menu = "Tools/Hephaestus Forge/Screen Audio/";
    private const string GameScene = "Assets/00_Scenes/GameScene.unity";

    [MenuItem(Menu + "1 Check Sources and Fields")]
    public static void Check()
    {
        RequireValid(Inspect(AudioBinding.Mode.Check));
        Debug.Log("음원과 대상 필드 확인 완료");
    }

    [MenuItem(Menu + "2 Assign Screen Audio")]
    public static void Assign()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            throw new InvalidOperationException("컴파일과 플레이를 먼저 끝내세요.");
        }
        if (EditorApplication.isUpdating || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            throw new InvalidOperationException("임포트와 프리팹 편집을 먼저 끝내세요.");
        }
        Check();
        RequireValid(Inspect(AudioBinding.Mode.Assign));
        Verify();
    }

    [MenuItem(Menu + "3 Check Assigned Audio")]
    public static void Verify()
    {
        RequireValid(AssignedErrors());
        Debug.Log("음원 연결 확인 완료. 씬 전용 참조는 GameScene에서 별도로 확인하세요.");
    }

    public static List<string> AssignedErrors() => Inspect(AudioBinding.Mode.Verify);

    private static List<string> Inspect(AudioBinding.Mode mode)
    {
        var errors = new List<string>();
        foreach (var targets in ScreenAudioPlan.Bindings.GroupBy(binding => binding.Path))
        {
            string path = targets.Key;
            Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
            {
                errors.Add(path + " 누락");
                continue;
            }
            if (mode != AudioBinding.Mode.Verify && EditorUtility.IsDirty(asset))
            {
                errors.Add(path + " 저장하지 않은 변경이 있습니다.");
                continue;
            }
            if (asset is GameObject prefab)
            {
                VisitPrefab(prefab, path, targets, mode, errors);
            }
            else
            {
                bool changed = false;
                int before = errors.Count;
                foreach (var target in targets)
                {
                    changed |= target.Visit(asset, mode, errors);
                }
                if (changed && errors.Count == before)
                {
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssetIfDirty(asset);
                }
            }
        }
        return errors;
    }

    private static void VisitPrefab(GameObject prefab, string path, IEnumerable<AudioBinding> targets,
        AudioBinding.Mode mode, List<string> errors)
    {
        bool write = mode == AudioBinding.Mode.Assign;
        var root = write ? PrefabUtility.LoadPrefabContents(path) : prefab;
        try
        {
            bool changed = false;
            int before = errors.Count;
            foreach (var target in targets)
            {
                changed |= target.VisitRoots(new[] { root }, mode, errors);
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

    [MenuItem(Menu + "4 Check Loaded GameScene")]
    public static void CheckScene()
    {
        var scene = SceneManager.GetSceneByPath(GameScene);
        Verify();
        RequireValid(SceneErrors(scene));
        Debug.Log("GameScene 음원 확인 완료");
    }

    public static List<string> SceneErrors(Scene scene)
    {
        if (!scene.isLoaded)
        {
            throw new InvalidOperationException("GameScene을 먼저 여세요.");
        }
        var errors = new List<string>();
        var roots = scene.GetRootGameObjects();
        foreach (var target in ScreenAudioPlan.SceneBindings)
        {
            target.VisitRoots(roots, AudioBinding.Mode.Verify, errors);
        }
        return errors;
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
