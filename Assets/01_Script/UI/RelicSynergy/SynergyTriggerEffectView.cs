using UnityEngine;
using UnityEngine.UI;

public class SynergyTriggerEffectView : MonoBehaviour
{
    [SerializeField] private SynergyBadgeView _badge;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private RectTransform _motion;

    [SerializeField] private Animator _motionLayer;
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private Accent[] _accents = System.Array.Empty<Accent>();

    // 전용 클립이 없는 경우에만 지정된 UI 그림을 움직인다.
    [System.Serializable]
    private sealed class Accent
    {
        public string Id;
        public Image[] Parts;
        public Sprite[] Sprites;
    }

    private Accent _active;

    private Vector2 _origin;
    private Vector3 _rest;
    private float _remaining;
    internal string PlayingId { get; private set; }

    internal static bool CanPlay(string id) => !string.IsNullOrEmpty(id) && id != "S05";

    private void Awake()
    {
        if (_motion == null || _group == null)
        {
            return;
        }
        _origin = _motion.anchoredPosition;
        _rest = _motion.localScale;
        _group.blocksRaycasts = false;
        PrepareAccents();
        ResetPose();
    }

    // 이름과 콤보 수치를 가리지 않도록 배지 아래에 두고 다음 발동에도 재사용한다.
    private void PrepareAccents()
    {
        if (_accents == null)
        {
            return;
        }
        foreach (var accent in _accents)
        {
            if (accent?.Sprites == null || accent.Parts is { Length: > 0 })
            {
                continue;
            }
            var sprites = TriggerSprites(accent.Id, accent.Sprites);
            accent.Parts = new Image[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                var node = new GameObject(accent.Id, typeof(RectTransform));
                node.layer = _motion.gameObject.layer;
                node.transform.SetParent(_motion, false);
                var image = node.AddComponent<Image>();
                image.raycastTarget = false;
                image.enabled = false;
                image.preserveAspect = true;
                image.sprite = sprites[i];
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0);
                image.rectTransform.sizeDelta = PartSize(accent.Id, i);
                accent.Parts[i] = image;
            }
        }
    }

    private Sprite[] TriggerSprites(string id, Sprite[] original)
    {
        if (_gameFeelArt == null || original.Length == 0)
        {
            return original;
        }
        if (id == "S01")
        {
            var feather = _gameFeelArt.Find("FX23")?.FrameAt(0);
            return feather != null ? new[] { original[0], feather, feather } : original;
        }
        if (id == "S06")
        {
            var loop = _gameFeelArt.Find("FX27")?.FrameAt(0);
            if (loop != null)
            {
                var sprites = (Sprite[])original.Clone();
                sprites[0] = loop;
                return sprites;
            }
        }
        return original;
    }

    private static Vector2 PartSize(string id, int index) => id switch
    {
        "S01" when index > 0 => new Vector2(24, 24),
        "S06" when index > 0 => new Vector2(18, 18),
        "S06" => new Vector2(128, 64),
        _ => new Vector2(128, 56)
    };

    public void Play(SynergyVisualCatalog catalog, SynergyDto rule, EnhanceResultDto result = null)
    {
        if (!isActiveAndEnabled || _badge == null)
        {
            return;
        }
        if (_motion == null || _group == null)
        {
            return;
        }
        if (!CanPlay(rule?.SynergyId))
        {
            return;
        }
        ResetPose();

        PlayingId = rule.SynergyId;
        string detail = rule.SynergyId == "S06" && result != null ? $"{result.NewCombo} 콤보 유지" : "발동!";
        _badge.Show(catalog, rule, false, detail);
        bool animated = false;
        if (HasMotion())
        {
            int state = Animator.StringToHash(rule.SynergyId);
            if (_motionLayer.HasState(0, state))
            {
                _motionLayer.Play(state, 0, 0f);
                animated = true;
            }
        }
        if (!animated && _accents != null)
        {
            _active = System.Array.Find(_accents, item => item?.Id == rule.SynergyId);
            DrawAccent(0);
        }
        _group.alpha = 1f;
        _remaining = 1f;
    }

    private void Update()
    {
        if (_remaining <= 0f)
        {
            return;
        }
        if (_group == null || _motion == null)
        {
            ResetPose();
            return;
        }

        _remaining = Mathf.Max(0f, _remaining - Time.unscaledDeltaTime / 0.45f);
        float t = 1f - _remaining;
        DrawAccent(t);
        _motion.anchoredPosition = _origin + Vector2.up * (48f * t);
        _motion.localScale = _rest * (1f + 0.2f * Mathf.Sin(t * Mathf.PI));
        _group.alpha = Mathf.Clamp01(_remaining * 3f);
        if (_remaining == 0f)
        {
            ResetPose();
        }
    }

    private bool HasMotion()
    {
        if (_motionLayer == null || !_motionLayer.isActiveAndEnabled)
        {
            return false;
        }
        return _motionLayer.runtimeAnimatorController != null;
    }

    // 첫 칸은 대표 그림, 나머지는 좌우 한 쌍씩이다.
    private void DrawAccent(float t)
    {
        if (_active?.Parts == null)
        {
            return;
        }
        float pulse = Mathf.Sin(Mathf.PI * t);
        for (int i = 0; i < _active.Parts.Length; i++)
        {
            var part = _active.Parts[i];
            if (part == null || part.sprite == null)
            {
                continue;
            }
            float side = i % 2 == 0 ? 1 : -1;
            var rect = part.rectTransform;
            part.enabled = true;
            part.raycastTarget = false;
            Vector2 position = Vector2.zero;
            Vector3 scale = Vector3.one;
            float rotation = 0;
            switch (_active.Id)
            {
                case "S01":
                    if (i == 0)
                    {
                        scale.x = Mathf.Abs(Mathf.Cos(2 * Mathf.PI * t));
                    }
                    else
                    {
                        position = new Vector2(side * 76 * pulse, 64 * t);
                        rotation = side * 60 * t;
                    }
                    break;
                case "S02":
                    position.x = side * Mathf.Lerp(72, -72, t);
                    rotation = side * 45;
                    break;
                case "S03":
                    if (i > 0 && _active.Parts.Length == 2)
                    {
                        // UI27은 좌우 월계관이 하나의 그림이다.
                        scale.x = Mathf.Lerp(1.4f, 1f, pulse);
                    }
                    else if (i > 0)
                    {
                        position.x = side * Mathf.Lerp(90, 42, pulse);
                        rotation = side * 30 * (1 - pulse);
                    }
                    break;
                case "S04":
                    position = Vector2.Lerp(new Vector2(-90, -40), new Vector2(90, 40), t);
                    rotation = 24;
                    break;
                case "S06":
                    if (i > 0)
                    {
                        position = new Vector2(side * 70, 40) * (1 - t);
                    }
                    break;
            }
            rect.anchoredPosition = position + Vector2.down * 64;
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            rect.localScale = scale * pulse;
        }
    }

    private void ClearAccents()
    {
        _active = null;
        if (_accents == null)
        {
            return;
        }
        foreach (var accent in _accents)
        {
            if (accent?.Parts == null)
            {
                continue;
            }
            foreach (var part in accent.Parts)
            {
                if (part == null)
                {
                    continue;
                }
                part.enabled = false;
                part.raycastTarget = false;
                part.rectTransform.anchoredPosition = Vector2.zero;
                part.rectTransform.localRotation = Quaternion.identity;
                part.rectTransform.localScale = Vector3.one;
            }
        }
    }

    private void OnDisable() => ResetPose();

    internal void CancelPlayback() => ResetPose();

    private void ResetPose()
    {
        PlayingId = null;
        _remaining = 0;
        ClearAccents();
        if (HasMotion())
        {
            _motionLayer.Rebind();
        }
        if (_group == null || _motion == null)
        {
            return;
        }
        _group.alpha = 0;
        _motion.anchoredPosition = _origin;
        _motion.localScale = _rest;
    }
}
