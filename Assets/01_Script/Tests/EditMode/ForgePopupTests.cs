using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;

// EditMode 어셈블리에서 직접 참조하지 않는 uGUI와 TMP는 필드 형식으로 연결한다.
public class ForgePopupTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private GameObject _root;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("Forge", typeof(RectTransform));
        _root.SetActive(false);
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_root);

    // SEL-TC-40·41·47, EQ-TC-37
    [Test]
    public void CancelFinalSaleThenOpenOrdinarySaleWithoutStaleWarnings()
    {
        UnityEngine.Object.DestroyImmediate(_root);
        var popup = UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<SellConfirmPopup>("Assets/02_Prefab/Sell/SellConfirm.prefab"));
        _root = popup.gameObject;
        Component Field(string name) => (Component)typeof(SellConfirmPopup).GetField(name, Private).GetValue(popup);
        var equipment = Field("_equipmentText");
        var question = Field("_questionText");
        var lost = Field("_lostEffectText");
        var cancel = Field("_cancelButton");
        var sell = Field("_sellButton");
        popup.Initialize();

        var manager = new EquipmentManager(EquipmentTestData.CreateMasterData());
        SalePreview Preview(int level, SaleConfirmLevel confirm, params string[] effects)
        {
            var item = new EquipmentInstance(new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = level });
            return new SalePreview(new[] { manager.GetDisplay(item) }, 250, 0, confirm, effects);
        }

        var ordinary = Preview(50, SaleConfirmLevel.Confirm);
        var first = popup.ConfirmAsync(Preview(99, SaleConfirmLevel.SpecialWarning, "B04", "B07"));
        Assert.IsFalse(popup.ConfirmAsync(ordinary).GetAwaiter().GetResult());
        StringAssert.Contains("+99", Text(equipment));
        StringAssert.Contains("+100", Text(question));
        StringAssert.Contains("복구할 수 없습니다", Text(question));
        StringAssert.Contains("모이라이", Text(lost));
        StringAssert.Contains("프로메테우스", Text(lost));
        Click(cancel);
        Assert.IsFalse(first.GetAwaiter().GetResult());
        Assert.IsFalse(_root.activeSelf);

        var second = popup.ConfirmAsync(ordinary);
        StringAssert.Contains("+50", Text(equipment));
        StringAssert.DoesNotContain("+100", Text(question));
        Assert.IsFalse(lost.gameObject.activeSelf);
        Assert.AreEqual("", Text(lost));
        Click(sell);
        Assert.IsTrue(second.GetAwaiter().GetResult());
        Assert.IsFalse(_root.activeSelf);
    }

    // BUF-TC-42~45
    [Test]
    public void NinthBuffMovesIntoFreedSlotAndCounterUpdates()
    {
        var bar = _root.AddComponent<BuffBarView>();
        var catalog = ScriptableObject.CreateInstance<BuffVisualCatalog>();
        try
        {
            Set(bar, "_catalog", catalog);
            var slots = new BuffIconView[8];
            var counters = new Component[8];
            var inactive = new GameObject[8];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = Child(_root, "Slot").AddComponent<BuffIconView>();
                slots[i] = slot;
                Bind(slot, "_frame");
                Bind(slot, "_icon");
                Bind(slot, "_gauge");
                Bind(slot, "_level");
                counters[i] = Bind(slot, "_counter");
                inactive[i] = Child(slot.gameObject, "Inactive");
                Set(slot, "_inactive", inactive[i]);
            }
            Set(bar, "_slots", slots);
            var overflow = Bind(bar, "_overflow");
            Type image = typeof(BuffBarView).GetField("_tip", Private).FieldType;
            var graphic = overflow.gameObject.AddComponent(image);
            overflow.GetType().GetProperty("targetGraphic").SetValue(overflow, graphic);
            var extra = Bind(bar, "_extraCount");
            Bind(bar, "_tip");
            Bind(bar, "_description");
            var manager = new BuffManager(new RequestStatusManager(), new BuffTimer(() => 0));
            bar.Initialize(new BuffUseCase(manager), b => b.SourceId, _ => "");
            _root.SetActive(true);
            string[] ids = { "SB04", "B05", "SB02", "R12", "B01", "B03", "B04", "B07", "B08" };
            void Apply(int removed, int uses)
            {
                var buffs = ids.Skip(removed).Select(id => new BuffStateDto
                {
                    SourceId = id,
                    RemainingUses = uses,
                    IsApplicable = id != "B08"
                });
                manager.ApplyStateChanges(JsonSerializer.SerializeToElement(new { buffs }));
            }

            var last = new BuffEventDto { BuffId = "B08" };
            Apply(0, 2);
            Assert.IsTrue(overflow.gameObject.activeSelf);
            Assert.AreEqual("+1", Text(extra));
            Assert.AreSame(overflow.transform, bar.EffectTarget(last));
            Assert.AreEqual("2회", Text(counters[0]));
            Assert.IsFalse(inactive[7].activeSelf);
            Apply(0, 1);
            Assert.AreEqual("1회", Text(counters[0]));
            Apply(1, 1);
            Assert.IsFalse(overflow.gameObject.activeSelf);
            Assert.AreEqual("", Text(extra));
            Assert.AreSame(slots[7].transform, bar.EffectTarget(last));
            Assert.AreEqual("1회", Text(counters[0]));
            Assert.IsTrue(inactive[7].activeSelf);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    private static GameObject Child(GameObject parent, string name)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent.transform, false);
        return child;
    }

    private static void Set(Component owner, string name, object value)
    {
        owner.GetType().GetField(name, Private).SetValue(owner, value);
    }

    private static Component Bind(Component owner, string name)
    {
        FieldInfo field = owner.GetType().GetField(name, Private);
        Type type = field.FieldType;
        if (type.Name == "TMP_Text")
        {
            type = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro", true);
        }
        Component component = Child(owner.gameObject, name).AddComponent(type);
        field.SetValue(owner, component);
        return component;
    }

    private static string Text(Component label) => (string)label.GetType().GetProperty("text").GetValue(label);

    private static void Click(Component button)
    {
        var click = (UnityEvent)button.GetType().GetProperty("onClick").GetValue(button);
        click.Invoke();
    }
}
