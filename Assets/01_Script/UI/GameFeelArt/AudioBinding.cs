#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// 하나의 직렬화 필드와 원본 WAV를 대조한다. 소스 전용 칸은 클립을 PlayOneShot으로 받는다.
public sealed class AudioBinding
{
    internal enum Mode { Check, Assign, Verify }

    public string Path { get; }
    public Type Owner { get; }
    public string Field { get; }
    public string ClipPath { get; }
    public int Index { get; }
    private readonly int _length;
    private readonly bool _source;
    private readonly bool _loop;
    private readonly int _count;

    public AudioBinding(string path, Type owner, string field, string clip, bool source = false,
        bool loop = false, int count = 1, int index = -1, int length = 0)
    {
        Path = path;
        Owner = owner;
        Field = field;
        ClipPath = clip == null ? null : "Assets/05_Audio/" + clip + ".wav";
        _source = source;
        _loop = loop;
        _count = count;
        Index = index;
        _length = length;
    }

    public List<string> Errors(Object owner, bool assigned)
    {
        var errors = new List<string>();
        Visit(owner, assigned ? Mode.Verify : Mode.Check, errors);
        return errors;
    }

    internal bool VisitRoots(GameObject[] roots, Mode mode, List<string> errors)
    {
        var owners = roots.SelectMany(root => root.GetComponentsInChildren(Owner, true)).ToArray();
        if (owners.Length != _count)
        {
            errors.Add($"{Path} {Owner.Name} {owners.Length}/{_count}");
            return false;
        }
        bool changed = false;
        foreach (var owner in owners)
        {
            changed |= Visit(owner, mode, errors);
        }
        return changed;
    }

    internal bool Visit(Object owner, Mode mode, List<string> errors)
    {
        string label = $"{Path} {Owner.Name}.{Field}";
        if (Index >= 0)
        {
            label += $"[{Index}]";
        }
        if (owner == null || !Owner.IsInstanceOfType(owner))
        {
            errors.Add(label + " 대상 누락");
            return false;
        }
        label += $" ({owner.name})";
        var clip = ClipPath == null ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null && ClipPath != null)
        {
            errors.Add(label + " 원본 누락 " + ClipPath);
            return false;
        }

        using var data = new SerializedObject(owner);
        var field = data.FindProperty(Field);
        var member = Owner.GetField(Field, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        var expected = _source ? typeof(AudioSource) : typeof(AudioClip);
        if (Index >= 0)
        {
            expected = expected.MakeArrayType();
        }
        if (field == null || member?.FieldType != expected)
        {
            errors.Add(label + " " + expected.Name + " 필드 필요");
            return false;
        }
        AudioSource template = null;
        if (Index >= 0)
        {
            if (field.arraySize != _length)
            {
                errors.Add($"{label} 배열 크기 {field.arraySize}/{_length}");
                return false;
            }
            if (owner is ForgeMusicView)
            {
                template = field.GetArrayElementAtIndex(0).objectReferenceValue as AudioSource;
                if (template == null)
                {
                    errors.Add(label + " 첫 음악 소스 누락");
                    return false;
                }
            }
            field = field.GetArrayElementAtIndex(Index);
        }
        var current = field.objectReferenceValue;
        if (current == null && field.objectReferenceInstanceIDValue != 0)
        {
            errors.Add(label + " 깨진 참조를 먼저 확인하세요.");
            return false;
        }
        if (_source)
        {
            return BindSource((Component)owner, field, template, clip, label, mode, errors);
        }

        if (current == clip)
        {
            return false;
        }
        if (current != null || mode == Mode.Verify)
        {
            errors.Add(label + " 누락 또는 다른 음원. 필요 " + ClipPath);
            return false;
        }
        if (mode != Mode.Assign)
        {
            return false;
        }
        field.objectReferenceValue = clip;
        return data.ApplyModifiedPropertiesWithoutUndo();
    }

    private bool BindSource(Component owner, SerializedProperty field, AudioSource template, AudioClip clip, string label,
        Mode mode, List<string> errors)
    {
        var source = field.objectReferenceValue as AudioSource;
        if (source == null)
        {
            if (mode == Mode.Verify)
            {
                errors.Add(label + " 소스 누락");
            }
            if (mode != Mode.Assign)
            {
                return false;
            }
            // 음악이나 다른 효과의 소스를 재사용하지 않는다.
            source = owner.gameObject.AddComponent<AudioSource>();
            if (template != null)
            {
                EditorUtility.CopySerialized(template, source);
            }
            source.playOnAwake = false;
            source.loop = _loop;
            source.clip = clip;
            if (Index < 0)
            {
                PrefabFields.Wire(owner, (Field, source));
            }
            else
            {
                field.objectReferenceValue = source;
                field.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            }
            return true;
        }

        if (!source.enabled || source.playOnAwake)
        {
            errors.Add(label + " 소스 활성화와 Play On Awake 해제 필요");
        }
        if (source.loop != _loop)
        {
            errors.Add(label + " 반복 설정 확인 필요");
        }
        if (source.clip != clip)
        {
            errors.Add(label + " 기존 소스의 클립 확인 필요 " + ClipPath);
        }
        return false;
    }
}
#endif
