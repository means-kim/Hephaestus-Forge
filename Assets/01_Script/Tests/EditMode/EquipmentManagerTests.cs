using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;

// 서버 응답이 장비 상태와 표시 값으로 바뀌고 카탈로그에 에셋이 있는지 확인한다.
public class EquipmentManagerTests
{
    private const string Active = @"{""instance_id"":""0b8f5ad2-3c1f-4a55-9a5e-1f0d4f3a6c11"",""equipment_id"":""EQ-004"",
        ""initial_level"":0,""current_level"":17,""highest_level"":22,""evolution_history"":[0,1,2,3,4],
        ""special_attempt_history"":[10,20],""protection_history"":[""R11""],""used_effects"":[""R19""],
        ""created_at"":""2026-12-22T07:12:21.123456+00:00"",""updated_at"":""2026-12-22T07:12:21+00:00""}";

    private EquipmentManager _manager;

    [SetUp]
    public void SetUp()
    {
        _manager = new EquipmentManager(EquipmentTestData.CreateMasterData());
    }

    [Test]
    public void ApplyStateChanges_활성과_보관_장비를_교체한다()
    {
        Apply(Active);

        Assert.That(_manager.Active.Location, Is.EqualTo(EquipmentLocation.Active));
        Assert.That(_manager.Active.CurrentLevel, Is.EqualTo(17));
        Assert.That(_manager.Active.HighestLevel, Is.EqualTo(22));
        Assert.That(_manager.Active.EvolutionHistory, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
        Assert.That(_manager.Active.UsedEffects, Is.EqualTo(new[] { "R19" }));
        Assert.That(_manager.Storage.Select(equipment => equipment?.SlotIndex), Is.EqualTo(new int?[] { null, 1, null, null, null }));

        Apply("null");
        Assert.That(_manager.Active, Is.Null);
    }

    [Test]
    public void ApplyStateChanges_장비가_없는_응답은_무시한다()
    {
        Apply(Active);
        _manager.ApplyStateChanges(Parse("{}"));

        Assert.That(_manager.Active, Is.Not.Null);
    }

    [Test]
    public void GetActiveEquipmentDisplay_상태가_바뀌면_표시_값을_알린다()
    {
        var displays = new List<EquipmentDisplay>();
        new GetActiveEquipmentDisplayUseCase(_manager).Changed += displays.Add;

        Apply(Active);
        Apply("null");

        Assert.That(displays[0].AssetKey, Is.EqualTo("equipment_004"));
        Assert.That(displays[0].Grade, Is.EqualTo(EquipmentGrade.Rare));
        Assert.That(displays[0].Emission, Is.EqualTo(0.6f).Within(0.0001f));
        Assert.That(displays[1], Is.Null);
    }

    [Test]
    public void GetStoredEquipmentDisplay_빈_칸을_null로_둔다()
    {
        Apply(Active);
        IReadOnlyList<EquipmentDisplay> displays = new GetStoredEquipmentDisplayUseCase(_manager).Execute();

        Assert.That(displays.Count, Is.EqualTo(5));
        Assert.That(displays[0], Is.Null);
        Assert.That(displays[1].Level, Is.EqualTo(17));
    }

    [Test]
    public void 교체와_복원_직후_활성과_보관_표시는_같은_응답을_사용한다()
    {
        var active = new GetActiveEquipmentDisplayUseCase(_manager);
        var stored = new GetStoredEquipmentDisplayUseCase(_manager);
        string other = Active.Replace("0b8f5ad2", "2b8f5ad2").Replace("\"current_level\":17", "\"current_level\":49");
        var pairs = new List<(int, int)>();
        active.Changed += item =>
        {
            var slots = stored.Execute();
            Assert.IsNull(slots[0]);
            Assert.AreNotEqual(item.InstanceId, slots[1].InstanceId);
            pairs.Add((item.Level, slots[1].Level));
        };
        void Restore(string current, string saved)
        {
            string slot = saved.Replace("{", @"{""slot_index"":1,");
            _manager.ApplyStateChanges(Parse($@"{{""active_equipment"":{current},""storage"":[null,{slot},null,null,null]}}"));
        }
        Restore(Active, other);
        Restore(other, Active);
        Restore(Active, other);
        CollectionAssert.AreEqual(new[] { (17, 49), (49, 17), (17, 49) }, pairs);
    }

    [Test]
    public void NameplateClearsAndRestoresWithStoredGrade()
    {
        var root = new UnityEngine.GameObject("Nameplate", typeof(UnityEngine.RectTransform));
        try
        {
            var view = root.AddComponent<EquipmentNameplateView>();
            var frame = root.AddComponent<UnityEngine.UI.Image>();
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>(
                "Assets/07_Data/Equipment/EquipmentVisualCatalog.asset");
            void Bind(string field, object value) => typeof(EquipmentNameplateView).GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, value);
            TMPro.TMP_Text Label(string field)
            {
                var node = new UnityEngine.GameObject(field, typeof(UnityEngine.RectTransform));
                node.transform.SetParent(root.transform, false);
                var label = node.AddComponent<TMPro.TextMeshProUGUI>();
                Bind(field, label);
                return label;
            }
            var name = Label("_nameText");
            var level = Label("_levelText");
            var grade = Label("_gradeText");
            Bind("_frame", frame);
            Bind("_catalog", catalog);
            var stored = new GetStoredEquipmentDisplayUseCase(_manager);
            view.Initialize(new GetActiveEquipmentDisplayUseCase(_manager));
            Apply(Active);
            Assert.AreEqual("rare", grade.text);
            Apply("null");
            Assert.IsFalse(root.activeSelf);
            Assert.IsEmpty(name.text);
            Assert.IsEmpty(level.text);
            Assert.IsEmpty(grade.text);
            Assert.IsNull(frame.sprite);
            Apply(Active.Replace("\"current_level\":17", "\"current_level\":14"));
            Assert.IsTrue(root.activeSelf);
            Assert.AreEqual("Equipment 2", name.text);
            Assert.AreEqual("+14", level.text);
            Assert.AreEqual("uncommon", grade.text);
            Assert.AreSame(catalog.GetFrame("frame_uncommon"), frame.sprite);
            Assert.AreEqual("rare", stored.Execute()[1].GradeName);
            AssertColors("#34D5BF", "#34D5BF");
            // 일반 등급은 글자만 밝게 하고 테두리는 등급 색을 유지한다. 승급하면 원래 색으로 돌아온다.
            Apply(Active.Replace("\"current_level\":17", "\"current_level\":4"));
            Assert.AreEqual("common", grade.text);
            AssertColors("#DCDCDC", "#929292");
            Apply(Active);
            AssertColors("#34D5BF", "#34D5BF");

            void AssertColors(string text, string border)
            {
                string Hex(UnityEngine.Color color) => "#" + UnityEngine.ColorUtility.ToHtmlStringRGB(color);
                Assert.AreEqual(text, Hex(name.color));
                Assert.AreEqual(text, Hex(grade.color));
                Assert.AreEqual(border, Hex(frame.color));
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 같은_단계의_다른_검으로_교체하면_이전_검의_승급을_무시한다()
    {
        var play = new PlayEquipmentEffectUseCase(_manager);
        var display = new GetActiveEquipmentDisplayUseCase(_manager);
        var owners = new List<System.Guid>();
        play.Growth += (owner, _) => owners.Add(owner);
        string sword = Active.Replace("\"current_level\":17", "\"current_level\":75");
        Apply(sword);
        var first = display.Execute();
        Apply("null");
        Assert.IsNull(display.Execute());
        play.ShowGrowth(first.InstanceId, 75, new[] { 15 });
        Apply(sword.Replace("0b8f5ad2", "2b8f5ad2"));
        var next = display.Execute();
        Assert.AreEqual(first.AssetKey, next.AssetKey);
        Assert.AreNotEqual(first.InstanceId, next.InstanceId);
        play.ShowGrowth(first.InstanceId, 75, new[] { 15 });
        play.ShowGrowth(next.InstanceId, 75, new[] { 15 });
        CollectionAssert.AreEqual(new[] { next.InstanceId }, owners);
    }

    [TestCase(49, null)]
    [TestCase(50, "FX21")]
    [TestCase(55, null)]
    [TestCase(75, "FX22")]
    [TestCase(80, null)]
    public void 등급_마법진은_현재_장비의_단계로_정한다(int level, string expected)
    {
        var play = new PlayEquipmentEffectUseCase(_manager);
        Apply(Active.Replace("\"current_level\":17", $"\"current_level\":{level}"));
        Assert.AreEqual(expected, play.GrowthCircleId);
        Apply("null");
        Assert.IsNull(play.GrowthCircleId);
    }

    [Test]
    public void EvolutionFlashCannotSurviveDropAndReturnBetweenFrames()
    {
        var root = new UnityEngine.GameObject("Evolution");
        try
        {
            var play = new PlayEquipmentEffectUseCase(_manager);
            var view = root.AddComponent<EvolutionEffectView>();
            var flash = root.AddComponent<UnityEngine.SpriteRenderer>();
            void Bind(string field, object value) => typeof(EvolutionEffectView).GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, value);
            Bind("_equipment", root.transform);
            Bind("_flash", flash);
            view.Initialize(play);
            string rare = Active.Replace("\"current_level\":17", "\"current_level\":15");
            Apply(rare);
            play.ShowGrowth(_manager.Active.InstanceId, 15, new[] { 3 });
            Apply(rare);
            Assert.Greater(flash.color.a, 0f);
            Apply(rare.Replace("\"current_level\":15", "\"current_level\":14"));
            Apply(rare);
            Assert.AreEqual(UnityEngine.Color.clear, flash.color);
            play.ShowGrowth(_manager.Active.InstanceId, 15, new[] { 3 });
            Apply(rare.Replace("0b8f5ad2", "2b8f5ad2"));
            Assert.AreEqual(UnityEngine.Color.clear, flash.color);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 하락한_같은_장비에_늦은_승급을_다시_표시하지_않는다()
    {
        var play = new PlayEquipmentEffectUseCase(_manager);
        int count = 0;
        play.Growth += (_, _) => count++;
        Apply(Active.Replace("\"current_level\":17", "\"current_level\":15"));
        var id = _manager.Active.InstanceId;
        play.ShowGrowth(id, 15, new[] { 3 });
        Assert.AreEqual(1, count);
        Apply(Active.Replace("\"current_level\":17", "\"current_level\":14"));
        play.ShowGrowth(id, 15, new[] { 3 });
        Assert.AreEqual(1, count);
    }

    [Test]
    public void PlayEquipmentEffect_연출_시간과_최종_외형을_알려_준다()
    {
        var play = new PlayEquipmentEffectUseCase(_manager);

        Assert.That(play.GetNewEquipmentSeconds(EquipmentEffect.NewEquipment), Is.EqualTo(0.25f));
        Assert.That(play.GetNewEquipmentSeconds(EquipmentEffect.NewEquipmentAfterSale), Is.EqualTo(0.2f));
        Assert.That(play.GetFinalEvolutionAssetKeys(), Is.EqualTo(("equipment_020", "equipment_001")));
    }

    [Test]
    public void FinalEvolution_모든_연출이_끝난_뒤에만_결과를_알린다()
    {
        var play = new PlayEquipmentEffectUseCase(_manager);
        var pending = new UniTaskCompletionSource();
        var requests = new List<EquipmentEffect>();
        int completed = 0;
        play.FinalEvolutionCompleted += () => completed++;
        play.Requested += effect =>
        {
            requests.Add(effect);
            return effect == EquipmentEffect.FinalEvolution ? pending.Task : UniTask.CompletedTask;
        };
        play.Requested += _ => UniTask.CompletedTask;

        play.ExecuteAsync(EquipmentEffect.None).GetAwaiter().GetResult();
        play.ExecuteAsync(EquipmentEffect.NewEquipment).GetAwaiter().GetResult();
        play.ExecuteAsync(EquipmentEffect.Evolution).GetAwaiter().GetResult();
        UniTask final = play.ExecuteAsync(EquipmentEffect.FinalEvolution);
        Assert.That(requests, Is.EqualTo(new[]
        {
            EquipmentEffect.NewEquipment, EquipmentEffect.Evolution, EquipmentEffect.FinalEvolution
        }));
        Assert.That(completed, Is.Zero);
        pending.TrySetResult();
        final.GetAwaiter().GetResult();
        Assert.That(completed, Is.EqualTo(1));
    }

    [Test]
    public void 장비_연출을_재초기화해도_요청마다_각_화면이_한번만_받는다()
    {
        var root = new UnityEngine.GameObject();
        try
        {
            var play = new PlayEquipmentEffectUseCase(_manager);
            var drop = root.AddComponent<NewEquipmentEffectView>();
            var flash = root.AddComponent<EvolutionEffectView>();
            var final = root.AddComponent<FinalEvolutionCinematicView>();
            for (int i = 0; i < 2; i++)
            {
                drop.Initialize(play);
                flash.Initialize(play);
                final.Initialize(play);
            }

            var field = typeof(PlayEquipmentEffectUseCase).GetField(nameof(play.Requested),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var handlers = ((System.Delegate)field.GetValue(play)).GetInvocationList();
            Assert.That(handlers.Select(handler => handler.Target), Is.EquivalentTo(new object[] { drop, flash, final }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 초심_취소는_완료를_알리지_않고_재시작만_알린다()
    {
        var play = new PlayEquipmentEffectUseCase(_manager);
        int completed = 0;
        play.FinalEvolutionCompleted += () => completed++;
        bool cancel = true;
        play.Requested += _ => cancel ? UniTask.FromCanceled() : UniTask.CompletedTask;

        var first = play.ExecuteAsync(EquipmentEffect.FinalEvolution);
        Assert.Catch<System.OperationCanceledException>(() => first.GetAwaiter().GetResult());
        Assert.That(completed, Is.Zero);
        cancel = false;
        play.ExecuteAsync(EquipmentEffect.FinalEvolution).GetAwaiter().GetResult();
        Assert.That(completed, Is.EqualTo(1));
    }

    [Test]
    public void Catalog_모든_에셋_키에_참조가_있다()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>(
            "Assets/07_Data/Equipment/EquipmentVisualCatalog.asset");
        EquipmentAppearanceResolver resolver = EquipmentTestData.CreateResolver();
        for (int level = 0; level <= 100; level += 5)
        {
            EquipmentVisualCatalog.EquipmentVisual visual = catalog.GetEquipment(resolver.GetDefinition(level).AssetKey);
            Assert.That(catalog.GetSprite(visual.AssetKey), Is.SameAs(visual.Sprite));
            Assert.That(visual.Sprite != null, $"+{level} 스프라이트");
            // 초심은 오라 대신 공간 왜곡을 쓴다.
            if (resolver.GetGrade(level) is >= EquipmentGrade.Rare and < EquipmentGrade.Transcendent)
            {
                Assert.That(visual.AuraPrefab != null, $"+{level} 오라");
                Assert.That(visual.ParticlePrefab != null, $"+{level} 파티클");
            }

            Assert.That(catalog.GetFrame(resolver.GetGradeData(level).FrameAssetKey) != null, $"+{level} 테두리");
        }

        Assert.That(catalog.DistortionPrefab != null, "공간 왜곡");
    }

    // EQ-TC-11·16·47·49, ENH-TC-61·82
    [TestCase(14, 15)]
    [TestCase(0, 100)]
    public void EquipmentViewChangesEffectsAcrossGradeBoundary(int from, int to)
    {
        var root = new UnityEngine.GameObject("Equipment");
        var effects = new UnityEngine.GameObject("Effects").transform;
        effects.SetParent(root.transform, false);
        var body = root.AddComponent<UnityEngine.SpriteRenderer>();
        var view = root.AddComponent<EquipmentView>();
        try
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentVisualCatalog>(
                "Assets/07_Data/Equipment/EquipmentVisualCatalog.asset");
            void Set(string name, object value)
            {
                typeof(EquipmentView).GetField(name, System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).SetValue(view, value);
            }
            Set("_catalog", catalog);
            Set("_body", body);
            Set("_effectRoot", effects);
            void Show(int level) => Apply(Active.Replace("\"current_level\":17", $"\"current_level\":{level}"));
            Show(from);
            view.Initialize(new GetActiveEquipmentDisplayUseCase(_manager));
            Assert.AreEqual(0, effects.childCount);
            var before = body.sprite;
            Assert.IsTrue(before != null);
            Show(to);
            if (to == 100)
            {
                Assert.AreSame(before, body.sprite);
                Assert.AreEqual(1, effects.childCount);
                var ring = effects.GetChild(0);
                StringAssert.StartsWith(catalog.DistortionPrefab.name, ring.name);
                Apply("null");
                Assert.IsFalse(root.activeSelf);
                Assert.IsNull(body.sprite);
                Assert.IsFalse(ring.gameObject.activeSelf);
                Show(0);
                Assert.IsTrue(root.activeSelf);
                Assert.AreSame(before, body.sprite);
                Assert.IsFalse(ring.gameObject.activeSelf);
                Show(100);
                Assert.AreEqual(1, effects.childCount);
                Assert.AreSame(ring, effects.GetChild(0));
                Assert.IsTrue(ring.gameObject.activeSelf);
                return;
            }

            Assert.AreEqual(2, effects.childCount);
            var aura = effects.GetChild(0).GetComponent<UnityEngine.SpriteRenderer>();
            float alpha = aura.color.a;
            float scale = aura.transform.localScale.x;
            Show(16);
            Assert.AreEqual(2, effects.childCount);
            Assert.Greater(aura.color.a, alpha);
            Assert.Greater(aura.transform.localScale.x, scale);
            var particles = effects.GetChild(1).GetComponent<UnityEngine.ParticleSystem>();
            float density = particles.emission.rateOverTimeMultiplier;
            for (int i = 0; i < 3; i++)
            {
                Show(14);
                Assert.IsFalse(aura.gameObject.activeSelf);
                Assert.IsFalse(particles.gameObject.activeSelf);
                Show(16);
                Assert.AreEqual(2, effects.childCount);
                Assert.AreSame(aura.transform, effects.GetChild(0));
                Assert.AreSame(particles.transform, effects.GetChild(1));
                Assert.IsTrue(aura.gameObject.activeSelf);
                Assert.IsTrue(particles.gameObject.activeSelf);
                Assert.AreEqual(density, particles.emission.rateOverTimeMultiplier);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private void Apply(string active)
    {
        string stored = Active.Replace("0b8f5ad2", "1b8f5ad2").Replace("{", @"{""slot_index"":1,""stored_order"":0,");
        _manager.ApplyStateChanges(Parse($@"{{""active_equipment"":{active},""storage"":[null,{stored},null,null,null]}}"));
    }

    private static JsonElement Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
