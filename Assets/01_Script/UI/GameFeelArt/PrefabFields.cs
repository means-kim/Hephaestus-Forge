#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

public static class PrefabFields
{
    // 인스펙터에 보이는 실제 필드만 연결한다. 잘못된 이름이나 타입이면 저장 전에 중단한다.
    public static void Wire(Component owner, params (string field, object value)[] bindings)
    {
        using var so = new SerializedObject(owner);
        foreach (var (field, value) in bindings)
        {
            var p = so.FindProperty(field);
            if (p == null)
            {
                throw new MissingFieldException(owner.GetType().Name, field);
            }
            if (value is Array items)
            {
                p.arraySize = items.Length;
                for (int i = 0; i < items.Length; i++)
                {
                    var element = p.GetArrayElementAtIndex(i);
                    element.objectReferenceValue = (UnityEngine.Object)items.GetValue(i);
                }
            }
            else if (value is int number)
            {
                p.intValue = number;
            }
            else
            {
                p.objectReferenceValue = (UnityEngine.Object)value;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        so.Update();
        foreach (var (field, value) in bindings)
        {
            var p = so.FindProperty(field);
            if (value is Array array)
            {
                for (int i = 0; i < array.Length; i++)
                {
                    if (p.GetArrayElementAtIndex(i).objectReferenceValue != (UnityEngine.Object)array.GetValue(i))
                    {
                        throw new InvalidOperationException(owner.name + "." + field + "[" + i + "]");
                    }
                }
            }
            else if (value is UnityEngine.Object expected && p.objectReferenceValue != expected)
            {
                throw new InvalidOperationException(owner.name + "." + field);
            }
        }
    }
}
#endif
