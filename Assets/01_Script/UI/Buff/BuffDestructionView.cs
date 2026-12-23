using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuffDestructionView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _shade;
    [SerializeField] private CanvasGroup _crack;
    [SerializeField] private CanvasGroup _beam;
    [SerializeField] private CanvasGroup _circle;
    [SerializeField] private CanvasGroup _fire;
    [SerializeField] private Image[] _shards;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private TMP_Text _inheritance;
    [SerializeField] private Image _replacement;
    [SerializeField] private AudioSource _ambient;
    [SerializeField] private AudioSource _blessing;
    private float _volume;
    private bool _played;

    public void Begin(Sprite replacement, string inheritance)
    {
        if (_ambient != null)
        {
            _volume = _ambient.volume;
        }
        _replacement.sprite = replacement;
        _inheritance.text = inheritance ?? "";
        _message.text = "신들의 축복\n강철은 부서졌으나,\n그대의 의지는 꺾이지 않았다.";
        _played = false;
        gameObject.SetActive(true);
    }

    public void Draw(BuffEffectPlan plan, float t)
    {
        bool special = plan.Special;
        float finish = Mathf.InverseLerp(plan.Total - 0.28f, plan.Total, t);
        float split = Mathf.InverseLerp(special ? 0.45f : 0, plan.Start, t);
        float light = Mathf.InverseLerp(plan.Start - 0.22f, plan.Start, t) * (1 - finish);
        _shade.alpha = special ? Mathf.InverseLerp(0.2f, 0.55f, t) * (1 - finish) : 0;
        _crack.alpha = special ? Mathf.InverseLerp(0.12f, 0.32f, t) * (1 - split) : 0;
        if (_ambient != null)
        {
            _ambient.volume = _volume * (1 - (0.8f * _shade.alpha));
        }
        for (int i = 0; i < _shards.Length; i++)
        {
            float angle = i * 2.4f;
            var shard = _shards[i];
            shard.color = new Color(1, 1, 1, Mathf.Sin(split * Mathf.PI));
            shard.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - split) * (split * 320);
            shard.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * split * 110);
        }
        _beam.alpha = _circle.alpha = plan.Count > 0 ? light : 0;
        _beam.transform.localScale = Vector3.one * (special ? 1.8f : 1);
        _circle.transform.localRotation = Quaternion.Euler(0, 0, 120 * t);
        _message.alpha = special && plan.Count > 0 ? Mathf.InverseLerp(plan.Start, plan.Start + 0.15f, t) * (1 - finish) : 0;
        if (_message.alpha > 0 && !_played)
        {
            if (_blessing != null)
            {
                _blessing.Play();
            }
            _played = true;
        }
        _inheritance.alpha = light;
        _replacement.enabled = _replacement.sprite != null && finish > 0;
        _replacement.rectTransform.anchoredPosition = Vector2.up * (210 * (1 - (finish * finish)));
        _fire.alpha = Mathf.InverseLerp(0.5f, 1, finish);
    }

    public void Close()
    {
        if (_ambient != null)
        {
            _ambient.volume = _volume;
        }
        if (_blessing != null)
        {
            _blessing.Stop();
        }
        gameObject.SetActive(false);
    }
}
