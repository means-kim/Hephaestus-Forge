using System;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 판매 확인창을 함께 쓰는 여러 경우가 세 해상도에서 잘리거나 겹치지 않는지 확인한다.
// 1280×720과 1920×1080의 논리 크기는 1920×1080, 1440×1080은 약 1663×1247, 2560×1080은 약 2217×935이다.
public class SellConfirmLayoutTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private GameObject _canvas;
    private SellConfirmPopup _popup;
    private RectTransform _panel;

    [SetUp]
    public void SetUp()
    {
        _canvas = new GameObject("Canvas", typeof(Canvas));
        _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var prefab = AssetDatabase.LoadAssetAtPath<SellConfirmPopup>("Assets/02_Prefab/Sell/SellConfirm.prefab");
        _popup = UnityEngine.Object.Instantiate(prefab, _canvas.transform, false);
        _popup.Initialize();
        _panel = (RectTransform)_popup.transform.Find("Panel");
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_canvas);

    [Test]
    public void 모든_경우가_창_안에_겹치지_않고_보인다(
        [Values("일반", "긴 이름", "특별 경고", "일괄", "무상")] string kind,
        [Values(1920, 1663, 2217)] int width)
    {
        float height = width == 1920 ? 1080f : width == 1663 ? 1247f : 935f;
        ((RectTransform)_canvas.transform).sizeDelta = new Vector2(width, height);
        _popup.ConfirmAsync(Preview(kind)).Forget();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);

        foreach (var text in _panel.GetComponentsInChildren<TMP_Text>())
        {
            text.ForceMeshUpdate(true, true);
            Assert.That(text.isTextOverflowing, Is.False, text.name);
            Assert.That(text.textBounds.size.x, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 1f), text.name);
            Assert.That(text.textBounds.size.y, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), text.name);
        }

        var screen = Bounds((RectTransform)_canvas.transform);
        var plate = Bounds((RectTransform)_panel.Find("TitlePlate"));
        var close = Bounds((RectTransform)_panel.Find("Close"));
        Contains(screen, Bounds(_panel), "Panel");
        Contains(screen, plate, "TitlePlate");
        var inner = Bounds((RectTransform)_panel.Find("Inner"));
        var rows = _panel.Cast<RectTransform>()
            .Where(row => row.gameObject.activeSelf && row.name is not ("Inner" or "TitlePlate" or "Close")).ToArray();
        for (int i = 0; i < rows.Length; i++)
        {
            Contains(inner, Bounds(rows[i]), rows[i].name);
            Assert.That(Bounds(rows[i]).Overlaps(plate), Is.False, rows[i].name);
            if (i > 0)
            {
                Assert.That(Bounds(rows[i]).yMax, Is.LessThanOrEqualTo(Bounds(rows[i - 1]).yMin + 0.1f), rows[i].name);
            }
        }
        foreach (string name in new[] { "Icon", "EquipmentText" })
        {
            Assert.That(Bounds((RectTransform)_panel.Find("Equipment/" + name)).Overlaps(close), Is.False, name);
        }
    }

    [Test]
    public void 장비_하나는_그림과_등급색으로_보이고_일괄은_목록으로_보인다()
    {
        var icon = Field<Image>("_icon");
        var name = Field<TMP_Text>("_equipmentText");
        _popup.ConfirmAsync(Preview("일반")).Forget();
        Assert.That(icon.gameObject.activeSelf, Is.True);
        Assert.That(icon.sprite, Is.Not.Null);
        StringAssert.Contains("<color=#34D5BF>+50", name.text);
        Assert.That(Field<TMP_Text>("_rewardText").text, Is.EqualTo("4,200 G"));
        Assert.That(Field<GameObject>("_ether").activeSelf, Is.True);
        Assert.That(Field<TMP_Text>("_etherText").text, Is.EqualTo("3"));

        Field<Button>("_cancelButton").onClick.Invoke();
        _popup.ConfirmAsync(Preview("일괄")).Forget();
        Assert.That(icon.gameObject.activeSelf, Is.False);
        StringAssert.Contains("장비 5개", name.text);

        // 에테르가 없으면 보석도 숨긴다.
        Field<Button>("_cancelButton").onClick.Invoke();
        _popup.ConfirmAsync(Preview("무상")).Forget();
        Assert.That(Field<GameObject>("_ether").activeSelf, Is.False);
        Assert.That(icon.gameObject.activeSelf, Is.True);
    }

    [TestCase("_closeButton", false)]
    [TestCase("_cancelButton", false)]
    [TestCase("_sellButton", true)]
    public void 버튼마다_정해진_답으로_닫힌다(string button, bool expected)
    {
        var answer = _popup.ConfirmAsync(Preview("일반"));
        Assert.That(_popup.gameObject.activeSelf, Is.True);
        Field<Button>(button).onClick.Invoke();
        Assert.That(answer.GetAwaiter().GetResult(), Is.EqualTo(expected));
        Assert.That(_popup.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 취소는_왼쪽_판매는_오른쪽에_있다()
    {
        var cancel = Field<Button>("_cancelButton").transform.position.x;
        Assert.That(cancel, Is.LessThan(Field<Button>("_sellButton").transform.position.x));
    }

    private static SalePreview Preview(string kind)
    {
        string[] effects = { "B04", "B07", "SB04" };
        return kind switch
        {
            "긴 이름" => Preview(98, "쿠사나기노츠루기", 99_999_999, 999, SaleConfirmLevel.Confirm, effects),
            "특별 경고" => Preview(99, "엑스칼리버", 125_000_000, 40, SaleConfirmLevel.SpecialWarning, effects),
            "일괄" => new SalePreview(Enumerable.Range(0, 5).Select(_ => Item(98, "엑스칼리버")).ToArray(),
                852_000, 60, SaleConfirmLevel.Confirm, Array.Empty<string>()),
            "무상" => Preview(40, "흐룬팅", 0, 0, SaleConfirmLevel.Confirm, "SB04"),
            _ => Preview(50, "서리의 클레이모어", 4_200, 3, SaleConfirmLevel.Confirm)
        };
    }

    private static SalePreview Preview(
        int level, string name, long gold, int ether, SaleConfirmLevel confirm, params string[] effects)
    {
        return new SalePreview(new[] { Item(level, name) }, gold, ether, confirm, effects);
    }

    private static EquipmentDisplay Item(int level, string name)
    {
        var definitions = EquipmentTestData.CreateDefinitions();
        definitions.ForEach(definition => definition.Name = name);
        // 실제 등급 이름처럼 두 글자로 적는다.
        var grades = EquipmentTestData.CreateGrades();
        grades.ForEach(grade => grade.DisplayName = "신화");
        var config = EquipmentTestData.CreateConfig();
        return new EquipmentDisplay(
            new EquipmentInstance(new EquipmentInstanceDto { InstanceId = Guid.NewGuid(), CurrentLevel = level }),
            new EquipmentAppearanceResolver(definitions, grades, config.AppearanceInterval),
            new EquipmentGlowCalculator(config));
    }

    private T Field<T>(string name) => (T)typeof(SellConfirmPopup).GetField(name, Private).GetValue(_popup);

    private static void Contains(Rect outer, Rect rect, string name)
    {
        Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 0.1f), name);
        Assert.That(rect.xMax, Is.LessThanOrEqualTo(outer.xMax + 0.1f), name);
        Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 0.1f), name);
        Assert.That(rect.yMax, Is.LessThanOrEqualTo(outer.yMax + 0.1f), name);
    }

    private static Rect Bounds(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }
}
