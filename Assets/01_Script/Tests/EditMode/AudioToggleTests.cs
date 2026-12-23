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

    private Outline Border(int index) => _toggles[index].GetComponent<Outline>();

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
