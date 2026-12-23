using System;
using System.Text.Json;
using NUnit.Framework;

public class EnhanceDisplayTests
{
    [Test]
    public void 최종_파괴_응답의_계승_장비와_축복과_다음_미리보기를_함께_읽는다()
    {
        var before = Guid.NewGuid();
        var after = Guid.NewGuid();
        var instance = Guid.NewGuid();
        var attempt = Guid.NewGuid();
        var response = JsonSerializer.Deserialize<RpcResponseDto<EnhanceResultDto>>($@"{{
            ""success"":true,""request_id"":""hit"",""save_version"":27,
            ""result"":{{""equipment_id"":""{before}"",""attempt_id"":""{attempt}"",
                ""is_final"":true,""is_destroyed"":true,""inherited_level"":49,""level_before"":99,
                ""initial_result"":""destroy"",""new_equipment_id"":""{after}"",
                ""buff_events"":[{{""type"":""acquire"",""instance_id"":""{instance}"",""buff_id"":""B03""}}]}},
            ""state_changes"":{{
                ""active_equipment"":{{""instance_id"":""{after}"",""current_level"":49}},
                ""buffs"":[{{""instance_id"":""{instance}"",""source_id"":""B03""}}],
                ""enhance"":{{""preview"":{{""equipment_id"":""{after}"",""level"":49,""is_affordable"":true}}}}
            }}
        }}");
        var result = response.Result;
        var changes = response.StateChanges;
        var active = new EquipmentInstance(changes.GetProperty("active_equipment").Deserialize<EquipmentInstanceDto>());
        var preview = changes.GetProperty("enhance").Deserialize<EnhanceStateDto>().Preview;
        var buff = changes.GetProperty("buffs")[0].Deserialize<BuffStateDto>();
        Assert.AreEqual(attempt, result.AttemptId);
        Assert.AreEqual(before, result.EquipmentId);
        Assert.IsTrue(result.IsFinal && result.IsDestroyed);
        Assert.AreEqual(after, result.NewEquipmentId);
        Assert.AreEqual(49, result.InheritedLevel);
        Assert.IsTrue(EnhanceGate.Matches(active, preview, false));
        Assert.AreEqual(instance, buff.InstanceId);
        Assert.AreEqual(buff.InstanceId, result.BuffEvents[0].InstanceId);
        Assert.AreEqual("acquire", result.BuffEvents[0].Type);
        Assert.AreEqual("B03", result.BuffEvents[0].BuffId);
    }

    [TestCase(98, 98, false, false, true)]
    [TestCase(98, 97, false, false, false)]
    [TestCase(98, 98, true, true, false)]
    [TestCase(99, 99, false, false, false)]
    [TestCase(99, 99, false, true, false)]
    [TestCase(99, 99, true, true, true)]
    [TestCase(100, 100, true, true, false)]
    public void 요청은_현재_검과_단계에_맞는_미리보기만_사용한다(
        int level, int previewLevel, bool finalPreview, bool challenge, bool expected)
    {
        var id = Guid.NewGuid();
        var item = new EquipmentInstance(new EquipmentInstanceDto { InstanceId = id, CurrentLevel = level });
        var preview = new EnhancePreviewDto { EquipmentId = id, Level = previewLevel, IsFinal = finalPreview };
        Assert.AreEqual(expected, EnhanceGate.Matches(item, preview, challenge));
        preview.EquipmentId = Guid.NewGuid();
        Assert.IsFalse(EnhanceGate.Matches(item, preview, challenge));
        Assert.IsFalse(EnhanceGate.Matches(null, preview, challenge));
    }

    [TestCase(10000L, false, false, 1L)]
    [TestCase(10001L, false, false, null)]
    [TestCase(null, false, false, null)]
    [TestCase(0L, true, true, null)]
    [TestCase(0L, true, false, null)]
    public void ShortageUsesExactBalanceAndServerDecision(long? gold, bool affordable, bool free, long? expected)
    {
        var data = new EnhanceStateDto
        {
            Preview = new EnhancePreviewDto { Cost = 10001, IsAffordable = affordable, IsFree = free }
        };
        var display = new EnhanceDisplay(EnhanceState.Idle, data, null, gold);
        Assert.AreEqual(expected, display.MissingGold);
        Assert.AreEqual(affordable, data.Preview.IsAffordable);
    }

    [Test]
    public void FinalPanelOnlyBindsMatchingPausedEquipment()
    {
        var first = Guid.NewGuid();
        var next = Guid.NewGuid();
        var data = new EnhanceStateDto
        {
            PausedEquipmentId = first,
            Preview = new EnhancePreviewDto { EquipmentId = first, IsFinal = true }
        };
        EnhanceDisplay Show() => new(EnhanceState.TargetReached, data, null);
        Assert.AreEqual(first, Show().FinalEquipmentId);
        data.PausedEquipmentId = next;
        Assert.IsNull(Show().FinalEquipmentId);
        data.Preview.EquipmentId = next;
        Assert.AreEqual(next, Show().FinalEquipmentId);
        Assert.IsNull(new EnhanceDisplay(EnhanceState.Requesting, data, null).FinalEquipmentId);
        data.Preview = null;
        Assert.IsNull(Show().FinalEquipmentId);
    }

    [Test]
    public void ExpiredPreviewKeepsComboAndOnlyEnabledTarget()
    {
        var preview = new EnhancePreviewDto
        {
            Probabilities = new EnhanceRatesDto { Success = 0.8m },
            Steps = Array.Empty<EnhanceStepDto>(),
            WithoutTimed = new EnhanceOddsDto
            {
                Probabilities = new EnhanceRatesDto { Success = 0.6125m, GreatSuccess = 0.05m },
                Steps = Array.Empty<EnhanceStepDto>()
            }
        };
        var data = new EnhanceStateDto { Combo = 7, TargetLevel = 40, Preview = preview };
        EnhanceDisplay Show(bool expired) => new(EnhanceState.Idle, data, new ProbabilityBreakdown(preview, expired));
        Assert.IsNull(Show(false).TargetLevel);
        Assert.AreEqual(80m, Show(false).Breakdown.Final.Success);
        data.IsTargetEnabled = true;
        var display = Show(true);
        Assert.AreEqual(40, display.TargetLevel);
        Assert.AreEqual(7, display.Combo);
        Assert.AreEqual(61.3m, display.Breakdown.Final.Success);
        Assert.AreEqual(5m, display.Breakdown.Final.GreatSuccess);
    }
}
