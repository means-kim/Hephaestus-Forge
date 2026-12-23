using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 슬롯마다 독립적인 연출 레이어를 둔다. 장비와 슬롯 본체는 위치 참조로만 사용한다.
public class RelicEffectView : MonoBehaviour
{
    [SerializeField] private RectTransform _slot;
    [SerializeField] private RectTransform _equipment;
    [SerializeField] private RectTransform _center;
    [SerializeField] private CanvasGroup _slotArtwork;
    [SerializeField] private Image _copy;
    [SerializeField] private Image _glow;
    [SerializeField] private Image _shade;
    [SerializeField] private Image _energy;
    [SerializeField] private Image _shield;
    [SerializeField] private Image _crack;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private RelicOverlayBurst _burst = new();
    [SerializeField] private AudioSource _audio;
    [SerializeField] private AudioClip _common;
    [SerializeField] private AudioClip _rare;
    [SerializeField] private AudioClip _legendary;
    [SerializeField] private AudioClip _trigger;
    [SerializeField] private AudioClip _protect;
    [SerializeField] private AudioClip _deplete;
    [SerializeField] private float _protectSeconds = 0.5f;

    private int _version;
    private System.IDisposable _protectionLock;
    private Color _color;
    private float _artworkAlpha;
    private Vector3 _iconScale;
    private Vector3 _shieldScale;
    private Vector2 _messageOrigin;
    private RectTransform[] _moving;
    private Vector3[] _origins;

    private void Awake()
    {
        _iconScale = _copy.transform.localScale;
        _shieldScale = _shield.transform.localScale;
        _messageOrigin = _message.rectTransform.anchoredPosition;
        _moving = new[] { _copy.rectTransform, _glow.rectTransform, _energy.rectTransform, _shield.rectTransform, _crack.rectTransform };
        _origins = System.Array.ConvertAll(_moving, rect => rect.anchoredPosition3D);
        foreach (var graphic in new Graphic[] { _copy, _glow, _energy, _shield, _shade, _crack, _message })
        {
            graphic.raycastTarget = false;
        }

        if (_slotArtwork != null)
        {
            _artworkAlpha = _slotArtwork.alpha;
        }

        ResetLayer();
    }

    private void OnDisable()
    {
        _version++;
        ResetLayer();
    }

    public async UniTask AcquireAsync(Sprite icon, RelicGradeDto grade, RelicAssetCatalog catalog, string key)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        int version = Begin(icon, grade);
        bool legendary = grade.Grade == "legendary";
        AudioClip clip = grade.Grade switch
        {
            "legendary" => _legendary,
            "rare" => _rare,
            _ => _common
        };
        var accent = catalog != null ? catalog.GetAccent(key) : null;
        bool fired = false;
        await AnimateAsync(version, (float)grade.AcquireDuration, t =>
        {
            if (legendary)
            {
                float opacity = Mathf.Min(t / 0.15f, (1f - t) / 0.05f);
                Show(_shade, Color.black, 0.7f * Mathf.Clamp01(opacity));
            }

            float appear = Ease(t, legendary ? 0.1f : 0f, 0.35f);
            float move = Ease(t, 0.5f, 0.8f);
            float bounce = Pulse(t, 0.8f, 0.95f);
            Vector3 position = Vector3.Lerp(_center.position, _slot.position, move);
            Pose(position, appear * (2f - move) + bounce * 0.25f, 1f - move + bounce);
            float age = legendary ? Mathf.InverseLerp(0.25f, 0.6f, t) : Mathf.InverseLerp(0, 0.8f, t);
            _burst.Draw(_center.position, age, _color, grade.Grade, false, accent);
            if (!fired && t >= (legendary ? 0.25f : 0f))
            {
                fired = true;
                Accent(catalog, key, clip);
            }
        });
        Finish(version);
    }

    public async UniTask PlayAsync(RelicEffectCue cue, Sprite icon, RelicGradeDto grade,
        RelicAssetCatalog catalog, string key, RequestStatusManager status = null)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        int version = Begin(icon, grade);
        if (cue.Message != null)
        {
            var accent = catalog != null ? catalog.GetAccent(key) : null;
            Accent(catalog, key, cue.IsProtection ? _protect : _trigger);
            void DrawAction(float t)
            {
                float pulse = Pulse(t, 0f, 0.8f);
                Pose(_slot.position, 1f + pulse * 0.25f, pulse);
                if (cue.IsProtection)
                {
                    Protect(t);
                    if (t < 0.5f)
                    {
                        _burst.Draw(_slot.position, t * 2, _color, grade.Grade, false, accent);
                    }
                    else
                    {
                        _burst.Draw(_equipment.position, (t - 0.5f) * 2, _color, grade.Grade, true);
                    }
                }
                else
                {
                    _energy.transform.position = Vector3.Lerp(_slot.position, _equipment.position, Ease(t, 0.1f, 0.8f));
                    Show(_energy, _color, pulse);
                    _burst.Draw(_energy.transform.position, t, _color, grade.Grade, false, accent);
                }

                float rise = Ease(t, cue.IsProtection ? 0.5f : 0f, 1f);
                _message.text = cue.Consumed && t >= 0.8f ? cue.Message + "  −1" : cue.Message;
                _message.rectTransform.anchoredPosition = _messageOrigin + Vector2.up * (64f * rise);
                _message.alpha = rise > 0f ? 1f - Ease(t, 0.85f, 1f) : 0f;
            }

            // 마지막 횟수를 썼더라도 보호 구간만 잠그고 뒤따르는 소멸은 기다리지 않는다.
            if (cue.IsProtection)
            {
                _protectionLock = status?.LockInput();
            }

            try
            {
                await AnimateAsync(version, cue.IsProtection ? _protectSeconds : 0.35f, DrawAction);
            }
            finally
            {
                if (version == _version)
                {
                    ReleaseProtection();
                }
            }
        }

        if (version != _version)
        {
            return;
        }

        if (cue.Depleted)
        {
            Sound(_deplete);
            await AnimateAsync(version, 0.32f, t =>
            {
                float shake = Mathf.Sin(t * 40f) * (1f - t);
                Pose(_slot.position, 1f - Ease(t, 0.45f, 0.7f), 0f);
                _copy.rectTransform.anchoredPosition += Vector2.right * (shake * 7f);
                _crack.transform.position = _copy.transform.position;
                Show(_crack, Color.white, Pulse(t, 0f, 0.65f));
                _burst.Draw(_slot.position, Mathf.InverseLerp(0.45f, 1, t), _color, grade.Grade, true);
            });
        }

        Finish(version);
    }

    private void Protect(float t)
    {
        float strength = Ease(t, 0f, 0.16f) * (1f - Ease(t, 0.36f, 0.8f));
        Show(_glow, _color, strength);
        _shield.transform.position = _equipment.position;
        float impact = Pulse(t, 0.36f, 0.5f);
        _shield.rectTransform.anchoredPosition += Vector2.right * (impact * Mathf.Sin(t * 120f) * 10f);
        _shield.transform.localScale = _shieldScale * (Ease(t, 0.16f, 0.36f) - impact * 0.2f);
        Show(_shield, _color, 1f - Ease(t, 0.5f, 0.8f));
    }

    private int Begin(Sprite icon, RelicGradeDto grade)
    {
        ResetLayer();
        _copy.sprite = icon;
        _copy.preserveAspect = true;
        _copy.enabled = icon != null;
        if (_slotArtwork != null && icon != null)
        {
            _slotArtwork.alpha = 0f;
        }

        if (!ColorUtility.TryParseHtmlString(grade.ColorHex, out _color))
        {
            _color = Color.white;
        }

        return ++_version;
    }

    private void Pose(Vector3 position, float scale, float glow)
    {
        _copy.transform.position = position;
        _copy.transform.localScale = _iconScale * scale;
        _glow.transform.position = position;
        Show(_glow, _color, glow);
    }

    private void Accent(RelicAssetCatalog catalog, string key, AudioClip fallback)
    {
        AudioClip sound = catalog != null ? catalog.GetSound(key) : null;
        Sound(sound != null ? sound : fallback);
    }

    private void Sound(AudioClip clip)
    {
        if (_audio != null && clip != null)
        {
            _audio.PlayOneShot(clip);
        }
    }

    private async UniTask AnimateAsync(int version, float seconds, System.Action<float> draw)
    {
        float elapsed = 0f;
        while (version == _version && elapsed < seconds)
        {
            draw(elapsed / seconds);
            await UniTask.NextFrame();
            elapsed += Time.unscaledDeltaTime;
        }

        if (version == _version)
        {
            draw(1f);
        }
    }

    private static float Ease(float t, float start, float end)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, t));
    }

    private static float Pulse(float t, float start, float end)
    {
        return Mathf.Sin(Mathf.PI * Mathf.InverseLerp(start, end, t));
    }

    private static void Show(Image image, Color color, float alpha)
    {
        color.a = Mathf.Clamp01(alpha);
        image.color = color;
        image.enabled = alpha > 0f;
    }

    private void Finish(int version)
    {
        if (version == _version)
        {
            ResetLayer();
        }
    }

    private void ResetLayer()
    {
        if (_slotArtwork != null)
        {
            _slotArtwork.alpha = _artworkAlpha;
        }

        for (int i = 0; i < _moving.Length; i++)
        {
            _moving[i].anchoredPosition3D = _origins[i];
        }

        _copy.enabled = false;
        _copy.sprite = null;
        _copy.transform.localScale = _iconScale;
        _glow.enabled = false;
        _energy.enabled = false;
        _shade.enabled = false;
        _crack.enabled = false;
        _shield.enabled = false;
        _shield.transform.localScale = _shieldScale;
        _message.alpha = 0f;
        _message.rectTransform.anchoredPosition = _messageOrigin;
        _burst.Clear();
        ReleaseProtection();
        if (_audio != null)
        {
            _audio.Stop();
        }
    }

    private void ReleaseProtection()
    {
        _protectionLock?.Dispose();
        _protectionLock = null;
    }
}
