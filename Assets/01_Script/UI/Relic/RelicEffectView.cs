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
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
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

    [SerializeField] private RectTransform _lava;
    [SerializeField] private RectTransform _counter;
    [SerializeField] private Animator _accentMotion;
    [SerializeField] private Image[] _echoes = System.Array.Empty<Image>();
    [SerializeField] private Image[] _smoke = System.Array.Empty<Image>();
    [SerializeField] private Sprite[] _smokeFrames = System.Array.Empty<Sprite>();

    private Vector3 _counterRest;
    private Quaternion _energyRest;
    private Sprite _energySprite;
    private Vector2 _energySize;
    private string _owner;
    private string _ownerRelicId;
    private string _playing;
    private bool _showingProtection;
    private int _version;
    private RelicPathGraphic _path;
    private Transform _pathParent;
    private Image _lightning;
    private bool _depleting;

    public void RefreshOwner(UserRelicDto item, RectTransform counter = null)
    {
        if (_counter == null && counter != null)
        {
            _counter = counter;
            _counterRest = counter.localScale;
        }
        bool replaced = item?.RelicId != _playing || _owner != item?.InstanceId;
        // 마지막 사용 응답에서 빈칸으로 갱신돼도 원래 아이콘의 소멸까지 재생한다.
        if (item == null && _depleting)
        {
            replaced = false;
        }
        if (_playing != null && replaced)
        {
            _version++;
            ResetLayer();
        }
        _owner = item?.InstanceId;
        _ownerRelicId = item?.RelicId;
    }

    private bool HasMotion()
    {
        if (_accentMotion == null || !_accentMotion.isActiveAndEnabled)
        {
            return false;
        }
        return _accentMotion.runtimeAnimatorController != null;
    }

    private System.IDisposable _protectionLock;
    private Color _color;
    private float _artworkAlpha;
    private Vector3 _iconScale;
    private Vector3 _shieldScale;
    private Vector2 _messageOrigin;
    private RectTransform[] _moving;
    private Vector3[] _origins;

    private bool HasLayer()
    {
        if (_slot == null || _equipment == null)
        {
            return false;
        }
        if (_center == null || _message == null)
        {
            return false;
        }
        if (_copy == null || _glow == null)
        {
            return false;
        }
        if (_shade == null || _energy == null)
        {
            return false;
        }
        return _shield != null && _crack != null;
    }

    private void Awake()
    {
        if (!HasLayer())
        {
            HideGraphics();
            return;
        }

        // 슬롯과 시너지 배지 뒤로 궤적만 보낸다. 아이콘과 발동 문구는 기존 레이어에 둔다.
        var bar = GetComponentInParent<RelicBarView>();
        _pathParent = bar != null ? bar.transform : _energy.transform.parent;
        _energyRest = _energy.transform.localRotation;
        _energySprite = _energy.sprite;
        _energySize = _energy.rectTransform.sizeDelta;
        _burst.Prepare(_energy);
        if (_smoke.Length == 0 && _smokeFrames.Length > 0)
        {
            _smoke = RelicOverlayBurst.CreateImages(_energy, "R19 Smoke", _smokeFrames.Length, 48);
            for (int i = 0; i < _smoke.Length; i++)
            {
                _smoke[i].sprite = _smokeFrames[i];
            }
        }
        if (_echoes.Length == 0)
        {
            _echoes = RelicOverlayBurst.CreateImages(_energy, "R20 Echo", 3, 48);
        }
        if (_counter != null)
        {
            _counterRest = _counter.localScale;
        }
        _iconScale = _copy.transform.localScale;
        _shieldScale = _shield.transform.localScale;
        _messageOrigin = _message.rectTransform.anchoredPosition;
        _moving = new[] { _copy.rectTransform, _glow.rectTransform, _energy.rectTransform, _shield.rectTransform, _crack.rectTransform };
        _origins = System.Array.ConvertAll(_moving, rect => rect.anchoredPosition3D);
        if (_slotArtwork != null)
        {
            _artworkAlpha = _slotArtwork.alpha;
        }

        ResetLayer();
    }

    private void OnDisable() => CancelPlayback();

    internal void CancelPlayback()
    {
        _version++;
        ResetLayer();
    }

    public void ClearProtection()
    {
        if (_showingProtection)
        {
            _version++;
            ResetLayer(stopAudio: false);
        }
    }

    public event System.Action<AudioDuckCause> DuckRequested;

    public async UniTask AcquireAsync(Sprite icon, RelicGradeDto grade, RelicAssetCatalog catalog, string key)
    {
        if (!isActiveAndEnabled || _moving == null)
        {
            return;
        }

        int version = Begin(icon, grade);
        // 에셋 키가 아닌 슬롯의 유물과 인스턴스로 획득 도중의 교체를 구분한다.
        _playing = _ownerRelicId;
        bool legendary = grade.Grade == "legendary";
        // 전용음이 나오는 0.25초보다 먼저 암전 시작에 맞춰 배경음을 낮춘다.
        if (legendary && grade.AcquireDuration > 0 && HasLayer())
        {
            DuckRequested?.Invoke(AudioDuckCause.LegendaryRelic);
        }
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
            if (t >= 0.5f)
            {
                // 이동 중에는 복제 아이콘 대신 실제 도착할 슬롯을 밝힌다.
                _glow.transform.position = _slot.position;
                Show(_glow, _color, move * (1f - Ease(t, 0.8f, 0.95f)) + bounce);
            }
            float age = legendary ? Mathf.InverseLerp(0.25f, 0.6f, t) : Mathf.InverseLerp(0, 0.8f, t);
            _burst.Draw(_center.position, age, _color, grade.Grade, false, accent);
            if (!fired && t >= (legendary ? 0.25f : 0f))
            {
                fired = true;
                Sound(clip);
            }
        });
        if (version != _version)
        {
            throw new System.OperationCanceledException();
        }
        Finish(version);
    }

    public async UniTask PlayAsync(RelicEffectCue cue, Sprite icon, RelicGradeDto grade,
        RelicAssetCatalog catalog, string key, RequestStatusManager status = null,
        bool audible = true, int appliedDelta = 0)
    {
        if (!isActiveAndEnabled || _moving == null)
        {
            return;
        }

        int version = Begin(icon, grade);
        _playing = cue.RelicId;
        _showingProtection = cue.Absorbs;
        _depleting = cue.Depleted;
        if (cue.Message != null)
        {
            var accent = catalog != null ? catalog.GetAccent(key) : null;
            if (audible && !cue.Depleted)
            {
                var trigger = _trigger != null || catalog == null ? _trigger : catalog.GetSound(key);
                Sound(cue.Absorbs ? _protect : trigger);
            }
            string message = cue.ActionText(appliedDelta, false);
            float seconds = cue.IsProtection ? _protectSeconds : 0.35f;
            bool fork = cue.RelicId == "R17" && !cue.IsChargingOnly;
            var lightning = fork && _gameFeelArt != null ? _gameFeelArt.Find("SS13") : null;
            bool useSheet = lightning?.FrameAt(0) != null;
            var chain = cue.BreaksChain && _gameFeelArt != null ? _gameFeelArt.Find("FX25")?.FrameAt(0) : null;
            var sigil = cue.RelicId == "R20" && _gameFeelArt != null ? _gameFeelArt.Find("FX26")?.FrameAt(0) : null;
            if (cue.RelicId == "R20")
            {
                _energy.sprite = sigil != null ? sigil : icon ?? _energySprite;
                if (sigil != null)
                {
                    _energy.rectTransform.sizeDelta = sigil.rect.size;
                }
                foreach (var echo in _echoes)
                {
                    if (echo != null)
                    {
                        echo.sprite = _energy.sprite;
                    }
                }
            }
            void DrawMotion(float t, float pulse)
            {
                bool incoming = cue.IsChargingOnly;
                Vector3 source = incoming ? _equipment.position : _slot.position;
                Vector3 target = incoming ? _slot.position : _equipment.position;
                if (cue.RelicId == "R18" && incoming)
                {
                    source = _lava != null ? _lava.position : _slot.position;
                    target = _equipment.position;
                }
                if (useSheet)
                {
                    DrawLightning(lightning.FrameAt(t * seconds), source, target);
                }
                else if (fork || cue.BreaksChain)
                {
                    if (_path == null)
                    {
                        _path = RelicPathGraphic.Create(_pathParent);
                        _path.transform.SetAsFirstSibling();
                    }
                    _path.Draw(cue.RelicId, source, target, t, chain);
                }
                if (cue.BreaksChain)
                {
                    DrawTrail(_smoke, source, target, t, true);
                }
                float travel = Ease(t, 0f, cue.Absorbs ? 0.36f : 0.8f);
                if (cue.RelicId == "R20")
                {
                    travel = ReturnTravel(t);
                    DrawTrail(_echoes, source, target, t, false);
                    _energy.transform.localRotation = _energyRest * Quaternion.Euler(0, 0, -360f * t);
                }
                _energy.transform.position = Vector3.Lerp(source, target, travel);
                Color tint = cue.Absorbs ? new Color32(98, 207, 255, 255) : _color;
                Show(_energy, sigil != null ? Color.white : tint, pulse);
                if (_counter != null && (cue.Charging || cue.Absorbs))
                {
                    _counter.localScale = _counterRest * (1f + 0.25f * Pulse(t, cue.Absorbs ? 0.8f : 0.5f, 1f));
                }
            }

            bool playMotion = !useSheet && !cue.IsChargingOnly;
            if (playMotion && HasMotion())
            {
                int state = Animator.StringToHash(cue.RelicId);
                if (_accentMotion.HasState(0, state))
                {
                    _accentMotion.Play(state, 0, 0f);
                }
            }
            string consumed = cue.ActionText(appliedDelta, true);
            void DrawAction(float t)
            {
                float pulse = Pulse(t, 0f, 0.95f);
                float beat = cue.RelicId == "R18" ? Mathf.Abs(Mathf.Sin(2f * Mathf.PI * t)) : pulse;
                Pose(_slot.position, 1f + beat * 0.25f, cue.Full ? Pulse(t, 0.6f, 1f) : beat);
                DrawMotion(t, pulse);
                if (cue.ShowsShield)
                {
                    Protect(t);
                    if (t < 0.5f)
                    {
                        _burst.Draw(_slot.position, t * 2, _color, grade.Grade, false, accent);
                    }
                    else
                    {
                        // 보호는 검 파편 대신 푸른 불꽃을 장비 쪽으로 모은다.
                        _burst.Draw(_equipment.position, 2f * (1f - t), new Color32(98, 207, 255, 255),
                            grade.Grade, false, accent);
                    }
                }
                else
                {
                    _burst.Draw(_energy.transform.position, t, _color, grade.Grade, false, accent);
                }

                float rise = Ease(t, cue.IsProtection ? 0.5f : 0f, 1f);
                _message.text = t >= 0.8f ? consumed : message;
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
                await AnimateAsync(version, seconds, DrawAction);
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

        _showingProtection = false;
        if (cue.Depleted)
        {
            if (audible)
            {
                Sound(_deplete);
            }
            await AnimateAsync(version, 0.32f, t =>
            {
                float shake = Mathf.Sin(t * 40f) * (1f - t);
                Pose(_slot.position, 1f - Ease(t, 0.45f, 0.7f), Pulse(t, 0f, 0.6f) * Mathf.Abs(Mathf.Sin(t * 18f)));
                _copy.rectTransform.anchoredPosition += Vector2.right * (shake * 7f);
                _glow.transform.position = _copy.transform.position;
                _crack.transform.position = _copy.transform.position;
                Show(_crack, Color.white, Pulse(t, 0f, 0.65f));
                _burst.Draw(_slot.position, Mathf.InverseLerp(0.45f, 1, t), _color, grade.Grade, true);
            });
        }

        Finish(version);
    }

    public static float ReturnTravel(float t)
    {
        return Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)));
    }

    // 전용 이미지가 준비된 칸만 사용한다. 잔상은 원본이 돌아오는 경로를 뒤따른다.
    private static void DrawTrail(Image[] images, Vector3 start, Vector3 end, float time, bool smoke)
    {
        if (images == null)
        {
            return;
        }
        for (int i = 0; i < images.Length; i++)
        {
            var image = images[i];
            if (image == null || image.sprite == null)
            {
                continue;
            }
            float delay = (float)(i + 1) / (images.Length + 1);
            float t = Mathf.Clamp01(time - delay * 0.22f);
            float alpha = Pulse(t, 0, 1) * (1 - delay) * (1 - Ease(time, 0.8f, 1f));
            var rect = image.rectTransform;
            if (smoke)
            {
                rect.position = Vector3.Lerp(start, end, delay);
                rect.anchoredPosition += new Vector2(Mathf.Sin(i * 3 + t * 7) * 16, t * 96);
                rect.localScale = Vector3.one * (0.5f + t);
                Show(image, new Color32(79, 39, 109, 255), alpha);
            }
            else
            {
                rect.position = Vector3.Lerp(start, end, ReturnTravel(t));
                rect.localRotation = Quaternion.Euler(0, 0, -360f * t);
                Show(image, Color.white, alpha);
            }
        }
    }

    private static void ClearTrail(Image[] images)
    {
        if (images == null)
        {
            return;
        }
        foreach (var image in images)
        {
            if (image != null)
            {
                Hide(image);
                image.rectTransform.anchoredPosition3D = Vector3.zero;
                image.rectTransform.localRotation = Quaternion.identity;
                image.rectTransform.localScale = Vector3.one;
            }
        }
    }

    private void Protect(float t)
    {
        float strength = Ease(t, 0f, 0.16f) * (1f - Ease(t, 0.36f, 0.8f));
        Show(_glow, _color, strength);
        _shield.transform.position = _equipment.position;
        float impact = Pulse(t, 0.36f, 0.5f);
        _shield.rectTransform.anchoredPosition += Vector2.right * (impact * Mathf.Sin(t * 120f) * 10f);
        _shield.transform.localScale = _shieldScale * (Ease(t, 0.16f, 0.36f) - impact * 0.2f);
        Show(_shield, new Color32(98, 207, 255, 255), 1f - Ease(t, 0.5f, 0.8f));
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
        while (version == _version)
        {
            if (!HasLayer())
            {
                CancelPlayback();
                return;
            }
            if (elapsed >= seconds)
            {
                draw(1f);
                return;
            }
            draw(elapsed / seconds);
            await UniTask.NextFrame();
            elapsed += Time.unscaledDeltaTime;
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
            // 일반 획득음(0.25초)은 아이콘 복귀(0.2초) 후에도 끝까지 재생한다.
            ResetLayer(stopAudio: false);
        }
    }

    private void ResetLayer(bool stopAudio = true)
    {
        // 참조가 사라져도 이전 연출의 잠금이 다음 입력까지 남지 않게 한다.
        ReleaseProtection();
        if (_path != null)
        {
            _path.ClearPath();
        }
        if (_playing != null && HasMotion())
        {
            _accentMotion.Rebind();
        }
        _playing = null;
        _showingProtection = false;
        _depleting = false;
        HideGraphics();
        _burst.Clear();
        if (stopAudio && _audio != null)
        {
            _audio.Stop();
        }
        if (_moving == null)
        {
            return;
        }
        if (_slotArtwork != null)
        {
            _slotArtwork.alpha = _artworkAlpha;
        }

        if (_counter != null)
        {
            _counter.localScale = _counterRest;
        }
        if (_energy != null)
        {
            _energy.transform.localRotation = _energyRest;
            _energy.sprite = _energySprite;
            _energy.rectTransform.sizeDelta = _energySize;
        }
        for (int i = 0; i < _moving.Length; i++)
        {
            if (_moving[i] != null)
            {
                _moving[i].anchoredPosition3D = _origins[i];
            }
        }

        if (_copy != null)
        {
            _copy.sprite = null;
            _copy.transform.localScale = _iconScale;
        }
        if (_shield != null)
        {
            _shield.transform.localScale = _shieldScale;
        }
        if (_message != null)
        {
            _message.rectTransform.anchoredPosition = _messageOrigin;
        }
    }

    // SS13의 아래 중앙을 목적지에 고정하고 윗부분을 발동 슬롯 쪽으로 향하게 한다.
    private void DrawLightning(Sprite frame, Vector3 source, Vector3 target)
    {
        if (frame == null)
        {
            Hide(_lightning);
            return;
        }
        var parent = _pathParent;
        if (_lightning == null)
        {
            var node = new GameObject("R17 Lightning", typeof(RectTransform));
            node.layer = _energy.gameObject.layer;
            node.transform.SetParent(parent, false);
            node.transform.SetAsFirstSibling();
            _lightning = node.AddComponent<Image>();
            _lightning.raycastTarget = false;
            _lightning.rectTransform.pivot = new Vector2(0.5f, 0);
        }
        var rect = _lightning.rectTransform;
        Vector2 axis = parent.InverseTransformPoint(source) - parent.InverseTransformPoint(target);
        rect.position = target;
        rect.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, axis));
        rect.sizeDelta = frame.rect.size * (axis.magnitude / frame.rect.height);
        _lightning.sprite = frame;
        _lightning.enabled = true;
    }

    private void HideGraphics()
    {
        Hide(_lightning);
        ClearTrail(_echoes);
        ClearTrail(_smoke);
        Hide(_copy);
        Hide(_glow);
        Hide(_energy);
        Hide(_shade);
        Hide(_crack);
        Hide(_shield);
        if (_message != null)
        {
            _message.alpha = 0f;
            _message.raycastTarget = false;
        }
    }

    private static void Hide(Image image)
    {
        if (image != null)
        {
            image.enabled = false;
            image.raycastTarget = false;
        }
    }

    private void ReleaseProtection()
    {
        _protectionLock?.Dispose();
        _protectionLock = null;
    }
}
