using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuffBarView : MonoBehaviour
{
    [SerializeField] private BuffVisualCatalog _catalog;
    [SerializeField] private BuffIconView[] _slots;
    [SerializeField] private Button _overflow;
    [SerializeField] private TMP_Text _extraCount;
    [SerializeField] private Image _tip;
    [SerializeField] private TMP_Text _description;

    private BuffUseCase _useCase;
    private Func<BuffStateDto, string> _name;
    private Func<BuffStateDto, string> _effect;
    private BuffStateDto _hover;
    private IReadOnlyList<BuffStateDto> _items;
    private IReadOnlyList<BuffStateDto> _previous;
    private bool _expanded;
    private int _seconds;
    private bool _paused;
    private IReadOnlyList<BuffEventDto> _arriving;

    // 서버 응답 없이 시간이 다 된 버프를 종료 연출에 알린다.
    public event Action<BuffEventDto> TimerEnded;

    public double RemainingMs => _useCase.RemainingMs;
    public bool Paused => _useCase.IsTimerPaused;

    public void Initialize(BuffUseCase useCase, Func<BuffStateDto, string> name, Func<BuffStateDto, string> effect)
    {
        if (_useCase != null)
        {
            _useCase.Changed -= Refresh;
        }

        _useCase = useCase;
        _name = name;
        _effect = effect;
        _useCase.Changed += Refresh;
        Refresh();
    }

    private void Awake()
    {
        _tip.sprite = _catalog.Get("UI03");
        _tip.type = Image.Type.Sliced;
        _tip.raycastTarget = false;
        _description.raycastTarget = false;
        _overflow.image.sprite = _catalog.Get("UI11");
        _overflow.image.type = Image.Type.Sliced;
        _overflow.onClick.AddListener(ToggleOverflow);
        _tip.gameObject.SetActive(false);
        if (_useCase == null)
        {
            _overflow.gameObject.SetActive(false);
            foreach (var slot in _slots)
            {
                slot.gameObject.SetActive(false);
            }
        }
    }

    private void OnEnable()
    {
        if (_useCase != null)
        {
            Refresh();
        }
    }

    private void OnDisable()
    {
        _hover = null;
        _expanded = false;
        _items = null;
        _previous = null;
    }

    private void OnDestroy()
    {
        if (_overflow != null)
        {
            _overflow.onClick.RemoveListener(ToggleOverflow);
        }
        if (_useCase != null)
        {
            _useCase.Changed -= Refresh;
        }
    }

    private void Update()
    {
        if (_useCase == null)
        {
            return;
        }

        IReadOnlyList<BuffStateDto> before = _items;
        _useCase.RefreshTimer();
        // 만료를 알리면 Refresh가 목록을 바꾼다.
        if (before != _items)
        {
            NotifyTimerEnd(before);
        }

        if (!_expanded && _hover == null)
        {
            return;
        }

        if (_seconds != BuffDisplayText.Seconds(RemainingMs) || _paused != Paused)
        {
            DrawTip();
        }
    }

    private void NotifyTimerEnd(IReadOnlyList<BuffStateDto> before)
    {
        BuffEventDto ending = BuffEffectPlan.TimerEnd(before, _items);
        if (ending != null)
        {
            TimerEnded?.Invoke(ending);
        }
    }

    public void OrderBySlot(List<BuffEventDto> awards) => BuffEffectPlan.OrderBySlot(awards, _items);

    // null이면 숨긴 칸을 모두 보인다.
    public void HoldArrivals(IReadOnlyList<BuffEventDto> awards)
    {
        if (_arriving == awards)
        {
            return;
        }

        _arriving = awards;
        MarkArrivals();
    }

    private void MarkArrivals()
    {
        for (int i = 0; i < _slots.Length; i++)
        {
            if (_slots[i] != null)
            {
                _slots[i].SetArriving(IsArriving(i));
            }
        }
    }

    private bool IsArriving(int index)
    {
        if (_arriving == null)
        {
            return false;
        }

        foreach (BuffEventDto award in _arriving)
        {
            if (BuffEffectPlan.FindSlot(_items, award) == index)
            {
                return true;
            }
        }

        return false;
    }

    private void Refresh()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        _previous = _items;
        _items = _useCase.Buffs;
        // 포인터가 움직이지 않으면 재정렬 뒤에도 Enter가 다시 오지 않는다.
        _hover = BuffDisplayText.RefreshHover(_previous, _items, _hover);
        _expanded &= _items.Count > BuffDisplayText.Capacity;
        for (int i = 0; i < BuffDisplayText.Capacity; i++)
        {
            if (i < _items.Count)
            {
                _slots[i].Bind(this, _catalog, _items[i], BuffEffectPlan.UsesDecreased(_previous, _items[i]));
            }
            else
            {
                _slots[i].gameObject.SetActive(false);
            }
        }

        MarkArrivals();
        int count = _items.Count - BuffDisplayText.Capacity;
        _overflow.gameObject.SetActive(count > 0);
        _extraCount.text = count > 0 ? $"+{count}" : "";
        DrawTip();
    }

    // 종료된 버프는 정렬 전 칸에서 사라진다. 숨긴 항목은 +N으로 모은다.
    public RectTransform EffectTarget(BuffEventDto item)
    {
        int index = BuffEffectPlan.FindSlot(_items, item);
        if (index < 0)
        {
            index = BuffEffectPlan.FindSlot(_previous, item);
        }
        if (index < 0)
        {
            return (RectTransform)transform;
        }
        return (RectTransform)(index < _slots.Length ? _slots[index].transform : _overflow.transform);
    }

    public void Hover(BuffStateDto item)
    {
        _expanded = false;
        _hover = item;
        DrawTip();
    }

    public void Leave(BuffStateDto item)
    {
        if (_hover != null && _hover == item)
        {
            _hover = null;
            DrawTip();
        }
    }

    private void ToggleOverflow()
    {
        _hover = null;
        _expanded = !_expanded;
        DrawTip();
    }

    private void DrawTip()
    {
        if (_tip == null || _description == null)
        {
            return;
        }
        _tip.gameObject.SetActive(_expanded || _hover != null);
        _seconds = BuffDisplayText.Seconds(RemainingMs);
        _paused = Paused;
        if (_expanded)
        {
            _description.text = string.Join("\n\n", _items.Skip(BuffDisplayText.Capacity).Select(Describe));
        }
        else if (_hover != null)
        {
            _description.text = Describe(_hover);
        }
    }

    private string Describe(BuffStateDto item)
    {
        return BuffDisplayText.Tooltip(item, _name(item), _effect(item), RemainingMs, Paused);
    }
}
