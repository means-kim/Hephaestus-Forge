using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EndingBirthView : MonoBehaviour
{
    [SerializeField] private CanvasGroup _flash;
    [SerializeField] private CanvasGroup _flame;
    [SerializeField] private CanvasGroup _myth;
    [SerializeField] private CanvasGroup _memories;
    [SerializeField] private Image[] _weapons;
    [SerializeField] private Image[] _motes;
    [SerializeField] private Image _sword;
    [SerializeField] private CanvasGroup _shine;
    [SerializeField] private TMP_Text _rank;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private AudioSource _strike;
    [SerializeField] private AudioSource _music;
    private bool _struck;

    public void Begin()
    {
        _struck = false;
        _rank.text = "+100   초월";
        _name.text = "초심";
        _sword.sprite = _weapons[0].sprite;
        Draw(0);
    }

    public void Draw(float t)
    {
        _flash.alpha = 1 - Mathf.InverseLerp(0, 0.5f, t);
        _flame.alpha = Mathf.InverseLerp(0.5f, 1, t) * (1 - Mathf.InverseLerp(3.5f, 4, t));
        _flame.transform.localPosition = Vector3.down * ((1 - _flame.alpha) * 160);
        _myth.alpha = Mathf.InverseLerp(1, 1.5f, t) * (1 - Mathf.InverseLerp(3, 3.5f, t));
        _memories.alpha = 1 - Mathf.InverseLerp(3.5f, 4, t);
        float recall = Mathf.InverseLerp(1.5f, 3, t);
        float radius = (1 - Mathf.InverseLerp(3, 3.5f, t)) * 280;
        for (int i = 0; i < _weapons.Length; i++)
        {
            float angle = (i * 2 * Mathf.PI / _weapons.Length) + recall;
            _weapons[i].enabled = recall * _weapons.Length > i;
            _weapons[i].rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        float simplify = Mathf.InverseLerp(4, 4.8f, t);
        int last = _weapons.Length - 1;
        _sword.sprite = _weapons[Mathf.RoundToInt(last * (1 - simplify))].sprite;
        _sword.color = Color.Lerp(Color.clear, Color.white, Mathf.InverseLerp(4, 5.3f, t));
        _shine.alpha = Mathf.InverseLerp(4.8f, 5.3f, t) * (0.8f + (0.15f * Mathf.Sin(t * 3)));
        _rank.alpha = Mathf.InverseLerp(5.8f, 6.3f, t);
        _name.alpha = Mathf.InverseLerp(6.3f, 7, t);
        for (int i = 0; i < _motes.Length; i++)
        {
            float phase = Mathf.Repeat((t * 0.35f) + (i * 0.618f), 1);
            _motes[i].color = new Color(1, 0.85f, 0.4f, _shine.alpha * Mathf.Sin(phase * Mathf.PI));
            _motes[i].rectTransform.anchoredPosition = new Vector2(220 * Mathf.Sin(i * 37 + phase), (phase - 0.5f) * 460);
        }
        if (t >= 5.3f && !_struck)
        {
            _struck = true;
            if (_strike != null)
            {
                _strike.Play();
            }
            if (_music != null)
            {
                _music.Play();
            }
        }
    }

    public void StopAudio()
    {
        if (_strike != null)
        {
            _strike.Stop();
        }
        if (_music != null)
        {
            _music.Stop();
        }
    }
}
