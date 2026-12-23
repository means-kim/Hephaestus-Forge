using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization;
using NUnit.Framework;
using UnityEngine.Scripting;

// WebGL 빌드는 코드에서 직접 부르지 않는 속성을 지운다. 보존 표시가 빠지면 에디터에서는 되고 빌드에서만 필드가 사라진다.
public class AnalyticsWebGlTests
{
    [TestCase(typeof(AnalyticsParticipationRequestDto), 1)]
    [TestCase(typeof(AnalyticsPreferenceDto), 1)]
    [TestCase(typeof(AnalyticsBatchDto), 3)]
    [TestCase(typeof(AnalyticsReceiptDto), 2)]
    public void 주고받는_모든_형식과_필드에_보존_표시가_있다(Type root, int expectedTypes)
    {
        var types = new HashSet<Type>();
        Collect(root, types);
        Assert.That(types.Count, Is.EqualTo(expectedTypes));
        foreach (Type type in types)
        {
            Assert.That(type.IsDefined(typeof(PreserveAttribute), false), Is.True, type.Name);
            foreach (PropertyInfo property in GetJsonProperties(type))
            {
                string name = $"{type.Name}.{property.Name}";
                Assert.That(property.IsDefined(typeof(PreserveAttribute), false), Is.True, name);
                Assert.That(property.IsDefined(typeof(JsonPropertyNameAttribute), false), Is.True, name);
            }
        }
    }

    // 목록과 중첩된 DTO까지 따라간다.
    private static void Collect(Type type, HashSet<Type> types)
    {
        foreach (Type argument in type.GetGenericArguments())
        {
            Collect(argument, types);
        }

        bool isDto = type.Assembly == typeof(AnalyticsBatchDto).Assembly;
        if (!isDto || !types.Add(type))
        {
            return;
        }

        foreach (PropertyInfo property in GetJsonProperties(type))
        {
            Collect(property.PropertyType, types);
        }
    }

    private static IEnumerable<PropertyInfo> GetJsonProperties(Type type)
    {
        return type.GetProperties().Where(property =>
            property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition != JsonIgnoreCondition.Always);
    }
}
