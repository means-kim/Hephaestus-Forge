using UnityEngine;

// 모루 위 활성 장비의 그림, 크기, 오라와 발광을 표시한다. 연출은 다른 화면이 맡는다.
public class EquipmentView : MonoBehaviour
{
    // 발광 수치를 오라의 투명도로 바꾸는 비율. 가장 밝은 외형도 1을 넘지 않는다.
    private const float AlphaPerEmission = 0.5f;

    [SerializeField] private EquipmentVisualCatalog _catalog;
    [SerializeField] private SpriteRenderer _body;
    [SerializeField] private Transform _effectRoot;

    private GetActiveEquipmentDisplayUseCase _getActiveEquipmentDisplayUseCase;
    private (string AssetKey, EquipmentGrade Grade) _shown;
    // 같은 프리팹을 쓰는 외형은 한 인스턴스를 공유한다. 보이지 않는 종류는 비활성 상태로 둔다.
    private SpriteRenderer _auraSource;
    private SpriteRenderer _aura;
    private ParticleSystem _particleSource;
    private Transform _distortionSource;
    private Transform _distortion;
    private ParticleSystem _particles;
    private float _density;
    private System.Guid? _owner;
    private float _brightness;
    private bool _nearTransition;
    private bool _modal;
    private Vector3 _origin;
    private readonly EquipmentAuraArt _auraArt = new();
    private Color _gradeColor;

    public void SetModal(bool modal) => _modal = modal;

    private void Awake() => _origin = _body.transform.localPosition;

    private void OnDisable()
    {
        if (_body != null)
        {
            _body.transform.localPosition = _origin;
            _body.color = Color.white;
        }
    }

    private void Update()
    {
        float intensity = _modal ? 0.2f : 1;
        float phase = Time.unscaledTime * 2;
        _body.transform.localPosition = _origin + Vector3.up * (0.03f * Mathf.Sin(phase) * intensity);
        float gloss = Mathf.Pow(Mathf.Max(0, Mathf.Cos(phase)), 12) * intensity;
        float light = 1 + 0.12f * gloss;
        _body.color = new Color(light, light, light, 1);
        if (_nearTransition && _aura != null)
        {
            Color color = _aura.color;
            color.a = _brightness * (1 - 0.2f * intensity * Mathf.Abs(Mathf.Sin(phase)));
            _aura.color = color;
        }
        _auraArt.Draw(_body, _gradeColor, Time.unscaledTime, intensity);
    }

    public void Initialize(GetActiveEquipmentDisplayUseCase getActiveEquipmentDisplayUseCase)
    {
        Unsubscribe();
        _getActiveEquipmentDisplayUseCase = getActiveEquipmentDisplayUseCase;
        _getActiveEquipmentDisplayUseCase.Changed += Show;
        Show(_getActiveEquipmentDisplayUseCase.Execute());
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_getActiveEquipmentDisplayUseCase != null)
        {
            _getActiveEquipmentDisplayUseCase.Changed -= Show;
        }
    }

    private void Show(EquipmentDisplay display)
    {
        if (display == null)
        {
            gameObject.SetActive(false);
            _owner = null;
            _body.sprite = null;
            _auraArt.Hide();
            Reuse(ref _distortion, ref _distortionSource, null);
            Reuse(ref _aura, ref _auraSource, null);
            Reuse(ref _particles, ref _particleSource, null);
            return;
        }

        ColorUtility.TryParseHtmlString(display.GradeColorHex, out Color color);
        // 초심은 낡은 철검과 에셋 키가 같으므로 등급도 비교한다.
        if (_owner != display.InstanceId || _shown != (display.AssetKey, display.Grade))
        {
            _owner = display.InstanceId;
            _shown = (display.AssetKey, display.Grade);
            ReplaceVisual(display, color);
        }

        _body.transform.localScale = Vector3.one * display.Scale;
        _nearTransition = display.NearTransition;
        _gradeColor = color;
        _gradeColor.a = Mathf.Clamp01(display.Emission * AlphaPerEmission);
        if (_particles != null && _particles.gameObject.activeSelf)
        {
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.rateOverTimeMultiplier = _density * Mathf.Clamp01(display.Emission * AlphaPerEmission);
        }
        if (_aura != null && _aura.gameObject.activeSelf)
        {
            color.a = Mathf.Clamp01(display.Emission * AlphaPerEmission);
            _aura.color = color;
            _brightness = color.a;
            _aura.transform.localScale = Vector3.one * display.AuraScale;
        }
        gameObject.SetActive(true);
    }

    private void ReplaceVisual(EquipmentDisplay display, Color color)
    {
        EquipmentVisualCatalog.EquipmentVisual visual = _catalog.GetEquipment(display.AssetKey);
        _body.sprite = visual?.Sprite;
        bool distortion = display.Grade == EquipmentGrade.Transcendent;
        bool glow = display.HasAura && !distortion;
        Transform ring = distortion && _catalog.DistortionPrefab != null ? _catalog.DistortionPrefab.transform : null;
        Reuse(ref _distortion, ref _distortionSource, ring);
        Reuse(ref _aura, ref _auraSource, glow ? visual?.AuraPrefab : null);
        _auraArt.Equip(_catalog, visual, display.Grade, glow);
        if (_particles != null)
        {
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (Reuse(ref _particles, ref _particleSource, glow ? visual?.ParticlePrefab : null))
        {
            // 새 인스턴스에서만 기준치를 읽어 배율이 교체마다 누적되지 않게 한다.
            _density = _particles.emission.rateOverTimeMultiplier;
        }

        if (_particles != null && _particles.gameObject.activeSelf)
        {
            ParticleSystem.MainModule particle = _particles.main;
            particle.startColor = color;
        }
    }

    private bool Reuse<T>(ref T instance, ref T source, T prefab) where T : Component
    {
        if (instance != null)
        {
            instance.gameObject.SetActive(false);
        }
        if (prefab == null)
        {
            return false;
        }
        if (source == prefab && instance != null)
        {
            instance.gameObject.SetActive(true);
            return false;
        }

        if (instance != null)
        {
            Destroy(instance.gameObject);
        }
        source = prefab;
        instance = Instantiate(prefab, _effectRoot);
        return true;
    }
}
