using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 풀의 각 항목은 아이콘 하나와 전용 Image 입자 묶음을 재사용한다.
public class BuffBurstView : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private Image _frame;
    [SerializeField] private Image _energy;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private Image[] _particles;

    private Vector3 _origin;
    private Vector3 _destination;
    private Color _color;
    private BuffEventDto _item;
    private float _elapsed;
    private float _delay;
    private AudioSource _sound;
    private AudioClip _pendingClip;
    private bool _decremented;

    public bool Busy => _item != null;
    public bool Acquisition => _item?.Type == "acquire";

    public void Begin(BuffEventDto item, BuffVisualCatalog catalog, Sprite energy, Color color,
        Vector3 origin, Vector3 destination, float delay, AudioSource sound, AudioClip clip)
    {
        _item = item;
        _origin = origin;
        _destination = destination;
        _color = color;
        _elapsed = 0;
        _delay = delay;
        _sound = sound;
        _pendingClip = clip;
        _icon.sprite = catalog.Get(item.BuffId);
        _frame.sprite = catalog.Get($"Level{item.Level}");
        _energy.sprite = energy;
        _energy.enabled = energy != null;
        _decremented = false;
        _label.text = Acquisition ? $"Lv.{item.Level}" : item.BeforeUses?.ToString() ?? "";
        if (item.Type == "end")
        {
            _label.text = "";
        }
        gameObject.SetActive(true);
        Draw(0, 0);
    }

    public void Fly(float delta, float flight)
    {
        _elapsed += delta;
        Draw(Mathf.Clamp01(_elapsed / 0.12f), flight);
    }

    public void Tick(float delta)
    {
        if (!Busy || Acquisition)
        {
            return;
        }
        _elapsed += delta;
        float p = Mathf.Clamp01((_elapsed - _delay) / 0.38f);
        if (p >= 1)
        {
            Release();
            return;
        }
        Draw(p, 0);
    }

    private void Draw(float p, float flight)
    {
        if (_pendingClip != null && _elapsed >= _delay)
        {
            if (_sound != null)
            {
                _sound.PlayOneShot(_pendingClip);
            }
            _pendingClip = null;
        }

        bool end = _item.Type == "end";
        bool trigger = _item.Type == "consume";
        float pulse = Mathf.Sin(p * Mathf.PI);
        float alpha = _elapsed < _delay ? 0 : Acquisition ? 1 - flight : 1 - p;
        float arc = Vector3.Distance(_origin, _destination) * 0.25f * Mathf.Sin(flight * Mathf.PI);
        transform.position = Vector3.Lerp(_origin, _destination, flight) + Vector3.up * arc;
        float scale = Acquisition ? p + (0.4f * pulse) : end ? 1 - p : 1 + (0.35f * pulse);
        transform.localScale = Vector3.one * (Acquisition ? 1 - (0.45f * flight) : 1);
        _icon.transform.localScale = Vector3.one * scale;
        _frame.transform.localScale = Vector3.one * scale;
        _icon.color = new Color(1, 1, 1, alpha);
        // 테두리 그림은 레벨별 색을 이미 가진다. 버프 고유색은 에너지와 입자에만 입힌다.
        _frame.color = _icon.color;
        Color tint = _color;
        _label.alpha = alpha;
        if (trigger && !_decremented)
        {
            if (p >= 0.4f)
            {
                _decremented = true;
                _label.text = _item.AfterUses?.ToString() ?? "";
            }
        }

        _energy.transform.position = trigger ? Vector3.Lerp(_origin, _destination, p) : transform.position;
        tint.a = end ? 0 : alpha * (Acquisition ? p : pulse);
        _energy.color = tint;
        _energy.transform.localScale = Vector3.one * EnergyScale(_item.BuffId, p);
        for (int i = 0; i < _particles.Length; i++)
        {
            var particle = _particles[i];
            bool thread = _item.BuffId == "B04";
            particle.enabled = i < (thread ? 3 : 3 + (_item.Level * 2));
            if (!particle.enabled)
            {
                continue;
            }
            tint.a = alpha * (Acquisition ? p : pulse);
            particle.color = tint;
            float angle = (i * (thread ? 2.0944f : 2.4f)) + (p * 5);
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (end ? 90 * p : 55);
            if (_item.BuffId == "B07")
            {
                offset.y += p * 110;
            }
            particle.transform.position = _energy.transform.position;
            particle.rectTransform.anchoredPosition += offset;
            particle.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
        }
    }

    private static float EnergyScale(string id, float p) => id switch
    {
        "B06" => 1 + (3 * p),
        "B08" => 1 - (0.45f * Mathf.Sin(p * Mathf.PI)),
        "B05" => 2 * p,
        "B02" => 1.5f,
        _ => 1
    };

    public void Release()
    {
        if (!Busy)
        {
            gameObject.SetActive(false);
            return;
        }
        _pendingClip = null;
        _sound = null;
        _item = null;
        gameObject.SetActive(false);
        _icon.sprite = null;
        _frame.sprite = null;
        _energy.sprite = null;
        _label.text = "";
        foreach (Image particle in _particles)
        {
            particle.enabled = false;
        }
    }
}
