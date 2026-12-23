using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BuffIconView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Image _frame;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _gauge;
    [SerializeField] private TMP_Text _level;
    [SerializeField] private TMP_Text _counter;
    [SerializeField] private GameObject _inactive;

    private BuffBarView _owner;
    private BuffStateDto _item;
    private Vector3 _rest;
    private float _pulse;
    private int _seconds;
    private CanvasGroup _group;

    // 획득 아이콘이 날아와 도착할 때까지 칸의 자리만 남기고 숨긴다.
    public void SetArriving(bool arriving)
    {
        if (_group == null)
        {
            if (!arriving)
            {
                return;
            }
            _group = gameObject.AddComponent<CanvasGroup>();
        }

        _group.alpha = arriving ? 0 : 1;
        _group.blocksRaycasts = !arriving;
    }

    public void Bind(BuffBarView owner, BuffVisualCatalog catalog, BuffStateDto item, bool usesDecreased)
    {
        if (_owner == null)
        {
            _rest = _counter.transform.localScale;
        }

        _owner = owner;
        ResetPose();
        _pulse = usesDecreased ? 1f : 0f;

        _item = item;
        _icon.sprite = catalog.Get(item.SourceId);
        _icon.preserveAspect = true;
        _icon.color = item.IsApplicable ? Color.white : Color.gray;
        _inactive.SetActive(!item.IsApplicable);
        _frame.sprite = catalog.Get(item.Level.HasValue ? $"Level{item.Level}" : "UI11");
        _frame.type = Image.Type.Sliced;
        _level.text = item.Level.HasValue ? $"Lv.{item.Level}" : "";
        _gauge.enabled = item.DurationMs.HasValue;
        _gauge.type = Image.Type.Filled;
        _gauge.fillMethod = Image.FillMethod.Radial360;
        _counter.text = BuffDisplayText.Counter(item, owner.RemainingMs);
        _seconds = -1;
        gameObject.SetActive(true);
    }

    public void OnPointerEnter(PointerEventData data) => _owner.Hover(_item);
    public void OnPointerExit(PointerEventData data) => _owner.Leave(_item);

    private void Update()
    {
        if (_item == null)
        {
            return;
        }

        if (_pulse > 0f)
        {
            _pulse = Mathf.Max(0, _pulse - Time.unscaledDeltaTime / 0.22f);
            _counter.transform.localScale = _rest * (1f + 0.3f * Mathf.Sin(_pulse * Mathf.PI));
        }

        if (_item.IsApplicable && _item.RemainingUses == 1)
        {
            _frame.canvasRenderer.SetAlpha(0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * 10f));
        }

        if (!_item.DurationMs.HasValue)
        {
            return;
        }

        double ms = _owner.RemainingMs;
        _gauge.fillAmount = BuffDisplayText.Fill(ms, _item.DurationMs.Value);
        bool blink = _item.IsApplicable && BuffDisplayText.Blink(ms, _owner.Paused);
        _frame.canvasRenderer.SetAlpha(blink ? 0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * 10f) : 1f);
        int seconds = BuffDisplayText.Seconds(ms);
        if (_seconds != seconds)
        {
            _seconds = seconds;
            _counter.text = BuffDisplayText.Counter(_item, ms);
        }
    }

    private void ResetPose()
    {
        _pulse = 0;
        if (_counter != null)
        {
            _counter.transform.localScale = _rest;
        }
        if (_frame != null)
        {
            _frame.canvasRenderer.SetAlpha(1f);
        }
    }

    private void OnDisable()
    {
        if (_owner != null)
        {
            _owner.Leave(_item);
            ResetPose();
            _item = null;
        }
    }
}
