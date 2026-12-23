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
    private SpriteRenderer _aura;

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
        gameObject.SetActive(display != null);
        if (display == null)
        {
            return;
        }

        ColorUtility.TryParseHtmlString(display.GradeColorHex, out Color color);
        // 초심은 낡은 철검과 에셋 키가 같으므로 등급도 비교한다.
        if (_shown != (display.AssetKey, display.Grade))
        {
            _shown = (display.AssetKey, display.Grade);
            ReplaceVisual(display, color);
        }

        _body.transform.localScale = Vector3.one * display.Scale;
        if (_aura != null)
        {
            color.a = Mathf.Clamp01(display.Emission * AlphaPerEmission);
            _aura.color = color;
            _aura.transform.localScale = Vector3.one * display.AuraScale;
        }
    }

    private void ReplaceVisual(EquipmentDisplay display, Color color)
    {
        _aura = null;
        foreach (Transform child in _effectRoot)
        {
            Destroy(child.gameObject);
        }

        EquipmentVisualCatalog.EquipmentVisual visual = _catalog.GetEquipment(display.AssetKey);
        _body.sprite = visual?.Sprite;
        if (display.Grade == EquipmentGrade.Transcendent)
        {
            Instantiate(_catalog.DistortionPrefab, _effectRoot);
        }
        else if (display.HasAura)
        {
            ShowAura(visual, color);
        }
    }

    private void ShowAura(EquipmentVisualCatalog.EquipmentVisual visual, Color color)
    {
        if (visual == null)
        {
            return;
        }

        _aura = Instantiate(visual.AuraPrefab, _effectRoot);
        ParticleSystem.MainModule particle = Instantiate(visual.ParticlePrefab, _effectRoot).main;
        particle.startColor = color;
    }
}
