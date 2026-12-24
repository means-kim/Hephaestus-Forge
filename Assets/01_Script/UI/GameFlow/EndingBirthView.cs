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
    [SerializeField] private AudioSource _birthSound;
    [SerializeField] private CanvasGroup _ring;
    [SerializeField] private CanvasGroup _whiteSword;
    [SerializeField] private Material _dissolve;
    private readonly BirthSilhouette _silhouette = new();
    private string _firstRun;
    private AudioClip _firstClip;
    private float _firstPitch;
    private float _restPitch;
    private bool _recall;
    private bool _struck;
    private bool _named;

    // 강화 사운드가 실제로 재생한 원본과 보정 후 피치를 전달한다.
    public void RememberFirstStrike(string runId, AudioClip clip, float pitch)
    {
        if (string.IsNullOrEmpty(runId) || clip == null)
        {
            return;
        }
        if (_firstRun == runId)
        {
            return;
        }
        _firstRun = runId;
        _firstClip = clip;
        _firstPitch = pitch;
    }

    public void Begin(string runId = null)
    {
        _struck = false;
        _named = false;
        _recall = _firstRun == runId && _firstClip != null;
        _restPitch = _strike == null ? 1 : _strike.pitch;
        _rank.text = "+100   초월";
        _name.text = "초심";
        _sword.sprite = _weapons[0].sprite;
        Draw(0);
    }

    public void Draw(float t)
    {
        _flash.alpha = 1 - Mathf.InverseLerp(0, 0.5f, t);
        if (_ring != null)
        {
            _ring.alpha = Mathf.InverseLerp(0, 0.5f, t) * (1 - Mathf.InverseLerp(0.5f, 1, t));
        }
        if (_whiteSword != null)
        {
            _whiteSword.alpha = Mathf.InverseLerp(4, 4.8f, t) * (1 - Mathf.InverseLerp(4.8f, 5.3f, t));
        }
        _flame.alpha = Mathf.InverseLerp(0.5f, 1, t) * (1 - Mathf.InverseLerp(3, 3.5f, t));
        // 솟아오른 뒤에는 원과 중심을 맞춘 채 함께 사라진다.
        _flame.transform.localPosition = Vector3.down * ((1 - Mathf.InverseLerp(0.5f, 1, t)) * 160);
        _myth.alpha = Mathf.InverseLerp(1, 1.5f, t) * (1 - Mathf.InverseLerp(3, 3.5f, t));
        _memories.alpha = 1 - Mathf.InverseLerp(3, 3.5f, t);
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
        _silhouette.Draw(_sword, _dissolve, t);
        _shine.alpha = Mathf.InverseLerp(4.8f, 5.3f, t) * (0.8f + (0.15f * Mathf.Sin(t * 3)));
        _rank.alpha = Mathf.InverseLerp(5.8f, 6.3f, t);
        _name.alpha = Mathf.InverseLerp(6.3f, 7, t);
        for (int i = 0; i < _motes.Length; i++)
        {
            float phase = Mathf.Repeat((t * 0.35f) + (i * 0.618f), 1);
            _motes[i].color = new Color(1, 0.85f, 0.4f, _shine.alpha * Mathf.Sin(phase * Mathf.PI));
            _motes[i].rectTransform.anchoredPosition = new Vector2(220 * Mathf.Sin(i * 37 + phase), (phase - 0.5f) * 460);
        }
        if (t >= 5.8f && !_named)
        {
            _named = true;
            if (_birthSound != null)
            {
                _birthSound.Play();
            }
        }
        if (t >= 5.3f && !_struck)
        {
            _struck = true;
            if (_strike != null)
            {
                _strike.pitch = _recall ? _firstPitch : 1;
                if (_recall)
                {
                    _strike.PlayOneShot(_firstClip);
                }
                else if (_strike.clip != null)
                {
                    _strike.Play();
                }
            }
            PlayMusic();
        }
    }

    private void OnDestroy() => _silhouette.Release();

    public void PlayMusic()
    {
        if (_music != null && !_music.isPlaying)
        {
            _music.Play();
        }
    }

    public void SetAudioPaused(bool paused)
    {
        SetPaused(_music, paused);
        SetPaused(_strike, paused);
        SetPaused(_birthSound, paused);
    }

    internal static void SetPaused(AudioSource source, bool paused)
    {
        if (source == null)
        {
            return;
        }
        if (paused)
        {
            source.Pause();
        }
        else
        {
            source.UnPause();
        }
    }

    public void StopAudio()
    {
        if (_birthSound != null)
        {
            _birthSound.Stop();
        }
        if (_struck && _strike != null)
        {
            _strike.Stop();
            _strike.pitch = _restPitch;
        }
        _struck = false;
        if (_music != null)
        {
            _music.Stop();
        }
    }
}
