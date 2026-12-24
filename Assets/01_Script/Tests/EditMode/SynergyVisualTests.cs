using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

public class SynergyVisualTests
{
    private static readonly SynergyConfigDto Config = new SynergyConfigDto
    {
        FirstCompletionDuration = 1.5m,
        CompletedBeforeDuration = 0.5m,
        ReactivationDuration = 0.3m
    };

    [Test]
    public void RebirthStaysInPurchaseCelebrationButNeverUsesTriggerSlots()
    {
        var change = new SynergyChangeDto
        {
            Activated = new[] { new SynergyActivationDto { SynergyId = "S05", Tier = "first_completion" } }
        };
        CollectionAssert.AreEqual(new[] { "S05" }, SynergyDisplay.CelebrationIds(change, new SynergyStatus[0]));
        var ids = new[] { "S05", "S06", "S06", null, "S05", "S02" };
        CollectionAssert.AreEqual(new[] { "S06", "S02" }, SynergyPanelView.TriggerOrder(ids));
    }

    [TestCase("first_completion", 1.5)]
    [TestCase("completed_before", 0.5)]
    [TestCase("reactivated_this_run", 0.3)]
    public void ServerTierSelectsDuration(string tier, double seconds)
    {
        var change = new SynergyChangeDto { Activated = new[] { new SynergyActivationDto { Tier = tier } } };
        Assert.That(SynergyDisplay.Duration(change, Config), Is.EqualTo((decimal)seconds));
    }

    [Test]
    public void DualIncludesAlreadyActiveBadgeAndDoesNotStackDurations()
    {
        var active = new[]
        {
            new SynergyStatus { SynergyId = "S01", IsActive = true },
            new SynergyStatus { SynergyId = "S02" },
            new SynergyStatus { SynergyId = "S03", IsActive = true }
        };
        var first = new SynergyActivationDto { SynergyId = "S03", Tier = "first_completion" };
        var change = new SynergyChangeDto { IsDual = true, Activated = new[] { first } };
        Assert.That(SynergyDisplay.CelebrationIds(change, active), Is.EqualTo(new[] { "S01", "S03" }));
        change.Activated = new[] { first, new SynergyActivationDto { SynergyId = "S01", Tier = "completed_before" } };
        Assert.That(SynergyDisplay.Duration(change, Config), Is.EqualTo(1.5m));
        change.Activated = new SynergyActivationDto[0];
        Assert.That(SynergyDisplay.CelebrationIds(change, active), Is.Empty);
    }

    [Test]
    public void DualReactivationLabelsOnlyTheReturningBadge()
    {
        var change = new SynergyChangeDto
        {
            IsDual = true,
            Activated = new[] { new SynergyActivationDto { SynergyId = "S03", Tier = "reactivated_this_run" } }
        };
        var kept = new SynergyDto { SynergyId = "S01", Name = "티케의 축복", EffectText = "성공 확률 +10%p" };
        var returning = new SynergyDto { SynergyId = "S03", Name = "신들의 가호", EffectText = "다음 강화 무료" };
        Assert.AreEqual("이중 시너지!", SynergyDisplay.CompletionHeading(change));
        Assert.That(SynergyDisplay.CompletionText(kept, change),
            Does.Contain(kept.Name).And.Contain("활성 유지").And.Contain(kept.EffectText).And.Not.Contain("재활성화"));
        Assert.That(SynergyDisplay.CompletionText(returning, change),
            Does.Contain(returning.Name).And.Contain("재활성화").And.Contain(returning.EffectText));
        change.IsDual = false;
        Assert.AreEqual("시너지 재활성화!", SynergyDisplay.CompletionHeading(change));
    }

    [Test]
    public void OnlyRegisteredRowsMayUseTheCatalogEffect()
    {
        var rule = new SynergyDto { RequiredRelicIds = new[] { "R01" }, EffectText = "성공 확률 +10%p" };
        var status = new SynergyStatus { Discovery = SynergyDiscoveryState.Revealed };
        var owned = new HashSet<string> { "R01" };
        string Row() => SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
        StringAssert.DoesNotContain(rule.EffectText, Row());
        status.EffectText = "이전 회차 효과";
        StringAssert.DoesNotContain(status.EffectText, Row());
        status.EffectText = null;
        status.Discovery = SynergyDiscoveryState.Completed;
        status.IsActive = true;
        status.OwnedCount = 1;
        Assert.That(Row(), Does.StartWith("활성화").And.Contain(rule.EffectText));
    }

    [Test]
    public void UndiscoveredRowsDoNotExposeComponentsOrEffects()
    {
        var rule = new SynergyDto { RequiredRelicIds = new[] { "R01", "R06", "R07" } };
        var status = new SynergyStatus { EffectText = "효과", Description = "비공개" };
        var owned = new HashSet<string> { "R01" };
        string hidden = SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
        Assert.That(hidden, Is.EqualTo("필요 유물 3개\n힌트"));
        status.Discovery = SynergyDiscoveryState.Completed;
        string text = SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
        Assert.That(text, Does.Contain("\n보유: R01 / 미보유: R06 · R07\n").And.Contain("효과").And.Not.Contain("비공개"));
        owned.Clear();
        Assert.That(SynergyDisplay.Details(status, rule, owned, id => id, "힌트"), Does.Contain("\n미보유: R01 · R06 · R07\n"));
        owned.UnionWith(rule.RequiredRelicIds);
        Assert.That(SynergyDisplay.Details(status, rule, owned, id => id, "힌트"), Does.Contain("\nR01 · R06 · R07\n"));
    }

    // 서버 유물명과 효과로 보유 조합 8가지를 모두 넣어 진행도·구성·효과가 한 줄씩 들어가는지 확인한다.
    [TestCase("행운의 청동 동전|대장장이의 부적|불굴의 쐐기", "성공 확률 +10%p, 일반 성공 확률 상한 98%")]
    [TestCase("불씨의 결정|헤라클레스의 망치|제우스의 번개", "대성공 확률 +15%p, 다음 대성공 확률 +20%p, 파괴 확률 +5%p")]
    [TestCase("대장장이의 부적|아테나의 방패|헤파이스토스의 심장", "보호 횟수 미소모 확률 50%, 다음 강화 무료")]
    [TestCase("단단한 숫돌|불굴의 쐐기|운명의 실타래", "미끄러짐 및 대실패 완전 방어, 다음 성공 확률 +10%p")]
    [TestCase("꺼지지 않는 불씨|프로메테우스의 불꽃|제우스의 번개", "파괴 장비 강화 단계 50% 계승, 최초 강화 확정 대성공, 파괴 확률 +5%p")]
    [TestCase("행운의 청동 동전|운명의 실타래|크로노스의 모래시계", "일반 실패 시 콤보 50% 유지, 5콤보마다 성공 확률 +3%p")]
    public void CompletedRowKeepsEachDetailOnOneLine(string names, string effect)
    {
        var rule = new SynergyDto { RequiredRelicIds = names.Split('|'), EffectText = effect };
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Relic/RelicBar.prefab");
        var rows = new SerializedObject(prefab.GetComponentInChildren<SynergyPanelView>(true)).FindProperty("_rows");
        var canvas = new GameObject("SynergyTest", typeof(Canvas));
        try
        {
            var row = Object.Instantiate((SynergyBadgeView)rows.GetArrayElementAtIndex(0).objectReferenceValue,
                canvas.transform, false);
            // 프리팹의 행은 처음에 꺼져 있다. 목록을 열 때처럼 활성화해야 TMP가 글자를 배치한다.
            row.gameObject.SetActive(true);
            var label = (TMP_Text)new SerializedObject(row).FindProperty("_details").objectReferenceValue;
            for (int mask = 0; mask < 8; mask++)
            {
                var owned = new HashSet<string>(rule.RequiredRelicIds.Where((_, i) => (mask & (1 << i)) != 0));
                var status = new SynergyStatus { Discovery = SynergyDiscoveryState.Completed, OwnedCount = owned.Count };
                label.text = SynergyDisplay.Details(status, rule, owned, id => id, "힌트");
                label.ForceMeshUpdate(true, true);
                Assert.AreEqual(3, label.textInfo.lineCount, label.text);
                Assert.IsFalse(label.isTextOverflowing, label.text);
                Assert.LessOrEqual(label.textBounds.size.x, label.rectTransform.rect.width, label.text);
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height, label.text);
                Assert.Greater(label.fontSize, label.fontSizeMin, label.text);
            }
        }
        finally
        {
            Object.DestroyImmediate(canvas);
        }
    }

    [Test]
    public void InheritanceSummaryPreservesChangedBalance()
    {
        var status = new SynergyStatus { Discovery = SynergyDiscoveryState.Completed };
        var rule = new SynergyDto
        {
            RequiredRelicIds = new[] { "A", "B", "C" },
            EffectText = "파괴 장비 강화 단계 50% 계승, 최초 강화 확정 대성공, 파괴 확률 +5%p"
        };
        string Row() => SynergyDisplay.Details(status, rule, new HashSet<string>(), id => id, "힌트");
        Assert.That(Row(), Does.EndWith("파괴 장비 강화 단계 50% 계승, 첫 강화 대성공 확정, 파괴율 +5%p"));
        status.EffectText = "파괴 장비 강화 단계 40% 계승, 최초 강화 확정 대성공, 파괴 확률 +4%p";
        Assert.That(Row(), Does.EndWith(status.EffectText));
    }

    [Test]
    public void CatalogMatchesSynergyIds()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<SynergyVisualCatalog>("Assets/07_Data/RelicSynergy/SynergyVisualCatalog.asset");
        for (int i = 1; i <= 6; i++)
        {
            string id = $"S{i:00}";
            Assert.That(catalog.Get(id).name, Does.StartWith(id + "_"));
        }
    }
}
