using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using NUnit.Framework;
using UnityEngine.Scripting;

// WebGL 빌드는 코드에서 직접 부르지 않는 속성을 지운다. 보존 표시가 빠지면 에디터에서는 되고 빌드에서만 필드가 사라진다.
public class AnalyticsWebGlTests
{
    // 속성 자체를 지우거나 JSON 이름을 바꾸면 보존 표시 검사만으로는 알 수 없다.
    [TestCase(typeof(AnalyticsParticipationRequestDto), "status notice_version sequence")]
    [TestCase(typeof(AnalyticsPreferenceDto), "participation_status notice_version")]
    [TestCase(typeof(AnalyticsBatchDto), "participation_sequence events")]
    [TestCase(typeof(AnalyticsEventDto),
        "event_id event_type event_sequence occurred_at run_id elapsed_ms active_ms content_id request_id data")]
    [TestCase(typeof(AnalyticsEventDataDto),
        "duration_ms interval_ms ether reason request_type attempt_index sent_at received_at latency_ms response_code " +
        "is_success is_timeout retry_count input_block_ms error_type error_system game_state current_level network_state previous_action build_type")]
    [TestCase(typeof(AnalyticsReceiptDto), "events")]
    [TestCase(typeof(AnalyticsEventReceiptDto), "event_id status reason")]
    public void 기존_JSON_필드가_빠지거나_바뀌지_않는다(Type type, string names)
    {
        var properties = GetJsonProperties(type).ToArray();
        Assert.That(properties.Select(property => property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name),
            Is.EquivalentTo(names.Split(' ')));
        foreach (PropertyInfo property in properties)
        {
            Assert.That(property.GetMethod?.IsPublic, Is.True, property.Name);
            Assert.That(property.SetMethod?.IsPublic, Is.True, property.Name);
        }
    }

    [Test]
    public void 중첩된_묶음과_수신_결과에서_영과_거짓과_실제_지연을_유지한다()
    {
        var data = new AnalyticsEventDataDto { LatencyMs = 2000, IsTimeout = false, RetryCount = 0 };
        var batch = new AnalyticsBatchDto { Events = new[] { new AnalyticsEventDto { EventId = "id", Data = data } } };
        JsonElement payload = new RpcRequestDto("request", null, "session", null, batch).Payload;
        JsonElement sent = payload.GetProperty("events")[0].GetProperty("data");
        Assert.That(sent.GetProperty("latency_ms").GetInt64(), Is.EqualTo(2000));
        Assert.That(sent.GetProperty("is_timeout").GetBoolean(), Is.False);
        Assert.That(sent.GetProperty("retry_count").GetInt32(), Is.Zero);
        Assert.That(sent.TryGetProperty("error_type", out _), Is.False);

        var receipt = JsonSerializer.Deserialize<AnalyticsReceiptDto>(
            @"{""events"":[{""event_id"":""id"",""status"":""retry"",""reason"":""temporary""}]}");
        AnalyticsEventReceiptDto item = receipt.Events.Single();
        Assert.That((item.EventId, item.NeedsRetry, item.Reason), Is.EqualTo(("id", true, "temporary")));
    }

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
