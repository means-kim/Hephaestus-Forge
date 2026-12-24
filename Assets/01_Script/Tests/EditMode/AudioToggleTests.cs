using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AudioToggleTests
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> _created = new();
    private EventSystem _events;
    private Transform _menu;
    private Toggle[] _toggles;

    [SetUp]
    public void Create()
    {
        _events = Add("Events", null, Vector3.zero).AddComponent<EventSystem>();
        _menu = Add("Menu", null, Vector3.zero).transform;
        var row = Add("AudioSettings", _menu, new Vector3(0, 800));
        var view = row.AddComponent<AudioToggleView>();
        var keys = new[] { "_music", "_effects", "_ambience" };
        _toggles = new Toggle[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            var item = Add(keys[i], row.transform, new Vector3((i - 1) * 192, 800));
            ((RectTransform)item.transform).sizeDelta = new Vector2(180, 56);
            var image = item.AddComponent<Image>();
            _toggles[i] = item.AddComponent<Toggle>();
            _toggles[i].targetGraphic = image;
            typeof(AudioToggleView).GetField(keys[i], Fields).SetValue(view, _toggles[i]);
        }
        view.Initialize(new AudioPreferenceUseCase(new AudioPreferenceManager(new MemoryPreferences())));
    }

    [TearDown]
    public void Clean()
    {
        foreach (var item in _created)
        {
            // 부모와 함께 이미 지워진 자식은 건너뛴다.
            if (item != null)
            {
                Object.DestroyImmediate(item);
            }
        }
        _created.Clear();
    }

    [Test]
    public void MovesBetweenSwitchesInOrder()
    {
        Assert.IsNull(_toggles[0].FindSelectableOnLeft());
        Assert.AreSame(_toggles[1], _toggles[0].FindSelectableOnRight());
        Assert.AreSame(_toggles[0], _toggles[1].FindSelectableOnLeft());
        Assert.AreSame(_toggles[2], _toggles[1].FindSelectableOnRight());
        Assert.IsNull(_toggles[2].FindSelectableOnRight());
    }

    [Test]
    public void VerticalMoveStaysInsideMenu()
    {
        AddButton("Forge", null, new Vector3(0, 700));
        var locked = AddButton("Locked", _menu, new Vector3(0, 600));
        locked.interactable = false;
        var start = AddButton("Start", _menu, Vector3.zero);
        Select(_toggles[1]);
        Assert.AreSame(start, _toggles[1].FindSelectableOnDown());
        Assert.IsNull(_toggles[1].FindSelectableOnUp());

        // 저장이 생겨 버튼이 바뀐 뒤에는 새 버튼을 찾는다.
        start.gameObject.SetActive(false);
        var resume = AddButton("Resume", _menu, Vector3.zero);
        Select(_toggles[0]);
        Assert.AreSame(resume, _toggles[0].FindSelectableOnDown());
    }

    [Test]
    public void KeyboardSelectionKeepsBorderUntilMoved()
    {
        Assert.IsFalse(Border(0).enabled);
        Select(_toggles[0]);
        Assert.IsTrue(Border(0).enabled);
        Exit(0);
        Assert.IsTrue(Border(0).enabled);
        Focus(0).OnDeselect(new BaseEventData(_events));
        Assert.IsFalse(Border(0).enabled);
    }

    [Test]
    public void PointerSelectionEndsWhenPointerLeaves()
    {
        Focus(1).OnSelect(new PointerEventData(_events));
        Assert.IsTrue(Border(1).enabled);
        Exit(1);
        Assert.IsFalse(Border(1).enabled);
    }

    [Test]
    public void BorderSurroundsSwitchWithoutTakingItsColorOrClicks()
    {
        Select(_toggles[1]);
        var outer = new Rect(-91, -29, 182, 58);
        var inner = new Rect(-88, -26, 176, 52);
        var sides = Borders(1);
        Assert.AreEqual(4, sides.Length);
        foreach (var side in sides)
        {
            Assert.IsNull(side.sprite);
            Assert.IsFalse(side.raycastTarget);
            Assert.AreEqual((Color)new Color32(255, 241, 221, 255), side.color);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_toggles[1].transform, side.transform);
            var area = Rect.MinMaxRect(bounds.min.x, bounds.min.y, bounds.max.x, bounds.max.y);
            // 띠는 바깥 테두리 안에 있고 스위치의 그림과 글자를 덮지 않는다.
            Assert.IsTrue(outer.Contains(area.center));
            Assert.IsFalse(inner.Overlaps(area));
            Assert.AreEqual(3, Mathf.Min(area.width, area.height), 0.001f);
        }
    }

    [Test]
    public void SwitchWithoutImageStillMoves()
    {
        Assert.AreEqual(3, _menu.GetComponentsInChildren<AudioToggleFocus>().Length);
        var row = Add("Plain", null, Vector3.zero);
        var view = row.AddComponent<AudioToggleView>();
        foreach (var key in new[] { "_music", "_effects", "_ambience" })
        {
            var toggle = Add(key, row.transform, Vector3.zero).AddComponent<Toggle>();
            typeof(AudioToggleView).GetField(key, Fields).SetValue(view, toggle);
        }
        view.Initialize(new AudioPreferenceUseCase(new AudioPreferenceManager(new MemoryPreferences())));
        Assert.IsEmpty(row.GetComponentsInChildren<AudioToggleFocus>());
        Assert.AreEqual(3, row.GetComponentsInChildren<AudioToggleNavigation>().Length);
    }

    private AudioToggleFocus Focus(int index) => _toggles[index].GetComponent<AudioToggleFocus>();

    private Image[] Borders(int index) => System.Array.FindAll(
        _toggles[index].GetComponentsInChildren<Image>(true), image => image.gameObject != _toggles[index].gameObject);

    // 네 변은 함께 켜지고 꺼진다.
    private Image Border(int index)
    {
        var sides = Borders(index);
        Assert.IsTrue(System.Array.TrueForAll(sides, side => side.enabled == sides[0].enabled));
        return sides[0];
    }

    private void Exit(int index) => Focus(index).OnPointerExit(new PointerEventData(_events));

    private void Select(Toggle toggle)
    {
        var data = new BaseEventData(_events);
        toggle.GetComponent<AudioToggleNavigation>().OnSelect(data);
        toggle.GetComponent<AudioToggleFocus>().OnSelect(data);
    }

    private Button AddButton(string name, Transform parent, Vector3 position) =>
        Add(name, parent, position).AddComponent<Button>();

    private GameObject Add(string name, Transform parent, Vector3 position)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent);
        item.transform.position = position;
        _created.Add(item);
        return item;
    }

    private sealed class MemoryPreferences : AudioPreferenceRepository
    {
        public override bool Load(AudioChannel channel) => true;

        public override void Save(AudioChannel channel, bool enabled)
        {
        }
    }
}
