using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class GameFeelArtTests
{
    [Test]
    public void OnlyApprovedIdsHaveSourcesAndEveryLastFrameIsVisible()
    {
        var entries = GameFeelArtAssignment.ReadSources();
        var ids = Enumerable.Range(15, 6).Select(i => $"FX{i:00}")
            .Concat(Enumerable.Range(5, 16).Select(i => $"SS{i:00}"))
            .Concat(Enumerable.Range(25, 8).Select(i => $"UI{i:00}"));
        CollectionAssert.AreEquivalent(ids, entries.Select(e => e.Id));
        var sheets = entries.Where(e => e.Clip != null).ToArray();
        Assert.AreEqual(16, sheets.Length);
        Assert.AreEqual(104, sheets.Sum(e => e.Frames.Length));
        foreach (var entry in sheets)
        {
            float last = (entry.Frames.Length - 0.5f) / entry.Clip.frameRate;
            Assert.IsNotNull(entry.FrameAt(last), entry.Id);
            Assert.AreEqual(entry.Frames.Last(), entry.FrameAt(last), entry.Id);
            float after = last + 1 / entry.Clip.frameRate;
            bool loop = entry.Id is "SS11" or "SS16" or "SS18";
            Assert.AreEqual(loop ? entry.Frames[0] : null, entry.FrameAt(after), entry.Id);
        }
    }

    [Test]
    public void BookStartsAtTopLeftAndEndsAtBottomRight()
    {
        var book = GameFeelArtAssignment.ReadSources().Single(e => e.Id == "SS17");
        for (int i = 0; i < 8; i++)
        {
            Assert.AreEqual(new Rect(288 * (i % 4), i < 4 ? 148 : 0, 288, 148), book.Frames[i].rect);
        }
    }

    [Test]
    public void MissingFrameOrClipIsReportedWithoutRequiringUnapprovedArt()
    {
        var catalog = ScriptableObject.CreateInstance<GameFeelArtCatalog>();
        try
        {
            var source = GameFeelArtAssignment.ReadSources().Single(e => e.Id == "SS13");
            using var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("_entries");
            entries.arraySize = 1;
            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("Id").stringValue = source.Id;
            var frames = entry.FindPropertyRelative("Frames");
            frames.arraySize = source.Frames.Length;
            for (int i = 0; i < frames.arraySize - 1; i++)
            {
                frames.GetArrayElementAtIndex(i).objectReferenceValue = source.Frames[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var missing = GameFeelArtAssignment.CatalogErrors(catalog, new[] { source }).ToArray();
            Assert.AreEqual(2, missing.Length);
            Assert.IsTrue(missing.All(error => error.Contains("SS13")));
            Assert.IsNull(catalog.Find("SS13").FrameAt(0));
            frames.GetArrayElementAtIndex(frames.arraySize - 1).objectReferenceValue = source.Frames.Last();
            entry.FindPropertyRelative("Clip").objectReferenceValue = source.Clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsEmpty(GameFeelArtAssignment.CatalogErrors(catalog, new[] { source }));
            Assert.IsNull(catalog.Find("FX21"));
            Assert.IsNull(catalog.Find("MK06"));
        }
        finally
        {
            Object.DestroyImmediate(catalog);
        }
    }

    [Test]
    public void CatalogAndExistingRelicAndFinalButtonReferencesMatch()
    {
        var errors = GameFeelArtAssignment.AssignedErrors(true);
        Assert.IsEmpty(errors, string.Join("\n", errors));
    }

    // 승인된 일괄 할당을 마친 뒤 이 시험을 직접 선택한다. 시험 자체는 아무것도 저장하지 않는다.
    [Test, Explicit("Assign Approved Art 실행 후 카탈로그와 프리팹 검사")]
    public void AssignedCatalogAndAllPrefabSlotsMatchApprovedSources()
    {
        var errors = GameFeelArtAssignment.AssignedErrors();
        Assert.IsEmpty(errors, string.Join("\n", errors));
    }
}
