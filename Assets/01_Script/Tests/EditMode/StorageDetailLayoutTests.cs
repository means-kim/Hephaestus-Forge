using System;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// 실제 프리팹의 상세 창에 장비를 그려 글자가 영역을 넘지 않는지 확인한다.
public class StorageDetailLayoutTests
{
    private static readonly string[] Labels = { "Count", "Name", "SelectAll/Label", "Swap/Label", "Sell/Label", "Close/Label" };
    private GameObject _canvas;
    private Transform _surface;
    private StorageDetailPopup _popup;
    private StorageViewModel _view;

    [SetUp]
    public void SetUp()
    {
        _canvas = new GameObject("Canvas", typeof(Canvas));
        _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920, 1080);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/02_Prefab/Storage/Storage.prefab");
        var root = UnityEngine.Object.Instantiate(prefab, _canvas.transform);
        _popup = root.GetComponentInChildren<StorageDetailPopup>(true);
        _popup.gameObject.SetActive(true);
        _surface = _popup.transform.Find("Surface");

        var equipment = new EquipmentManager(EquipmentTestData.CreateMasterData());
        _view = new StorageViewModel(new StorageSlots(Item(null, 20), Enumerable.Range(0, 5)
            .Select(i => i == 2 ? null : Item(i, 85 + i)).ToArray(), 5), equipment.GetDisplay, Array.Empty<BuffStateDto>());
    }

    [TearDown]
    public void TearDown() => UnityEngine.Object.DestroyImmediate(_canvas);

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(4)]
    public void 고른_수에_맞는_글자가_영역_안에_보인다(int count)
    {
        Draw(count, 123_456_789_012, 999);

        foreach (string path in Labels)
        {
            var label = _surface.Find(path).GetComponent<TMP_Text>();
            label.ForceMeshUpdate();
            Assert.That(label.preferredWidth, Is.GreaterThan(0), path);
            Assert.That(label.textBounds.size.x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), path);
        }
        Assert.That(_surface.Find("Count").GetComponent<TMP_Text>().text, Is.EqualTo("4/5"));
        Assert.That(_surface.Find("Reward").gameObject.activeSelf, Is.EqualTo(count > 0));
        Assert.That(_surface.Find("SelectAll/Checked").gameObject.activeSelf, Is.EqualTo(count == 4));
        Assert.That(_surface.Find("Item").GetComponent<Image>().enabled, Is.False, "그림이 없으면 숨긴다");
    }

    [Test]
    public void 판매가는_한_줄에_들어가고_에테르가_없으면_숨긴다()
    {
        Draw(4, 123_456_789_012, 999);
        var reward = (RectTransform)_surface.Find("Reward");
        LayoutRebuilder.ForceRebuildLayoutImmediate(reward);
        Assert.That(LayoutUtility.GetPreferredWidth(reward), Is.LessThanOrEqualTo(reward.rect.width));
        Assert.That(reward.Find("Ether").gameObject.activeSelf, Is.True);

        Draw(1, 1500, 0);
        Assert.That(reward.Find("Ether").gameObject.activeSelf, Is.False);
        Assert.That(reward.Find("EtherIcon").gameObject.activeSelf, Is.False);
    }

    [Test]
    public void 닫기_버튼과_X가_모두_창을_닫는다()
    {
        int closed = 0;
        _popup.Initialize(_ => { }, () => { }, () => { }, () => { }, () => closed++);
        _surface.Find("Close").GetComponent<Button>().onClick.Invoke();
        _surface.Find("CloseIcon").GetComponent<Button>().onClick.Invoke();
        Assert.That(closed, Is.EqualTo(2));
    }

    private void Draw(int count, long gold, int ether)
    {
        EquipmentDisplay[] items = _view.Items.Where(item => item != null).Take(count).ToArray();
        SalePreview preview = count == 0 ? null
            : new SalePreview(items, gold, ether, SaleConfirmLevel.None, Array.Empty<string>());
        _popup.Render(_view, items.Select(item => item.InstanceId).ToArray(), preview, _ => null);
    }

    private static EquipmentInstance Item(int? slot, int level)
    {
        return new EquipmentInstance(new EquipmentInstanceDto
        {
            InstanceId = Guid.NewGuid(),
            SlotIndex = slot,
            StoredOrder = slot,
            CurrentLevel = level,
            InitialLevel = 0
        });
    }
}
