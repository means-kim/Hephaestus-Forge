using UnityEngine;

// 강화 결과를 받으면 대장간 망치를 한 번 내려친다.
public class HammerView : MonoBehaviour
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    [SerializeField] private ForgeStageView _forgeStageView;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        ResetImpact();
        Unsubscribe();
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.StrikeRequested += Strike;
        _playEnhanceEffectUseCase.Cancelled += ResetImpact;
    }

    // ForgeStageView.Advance와 동일한 접촉·잔광 구간. 결과음 시계와 분리한다.
    private const float Contact = 0.14f;
    private const float ImpactDuration = 0.38f;
    private readonly ForgeArtLayer _burst = new();
    private readonly ForgeArtLayer _rays = new();
    private readonly ForgeArtLayer _dust = new();
    private readonly ForgeArtLayer _sparks = new();
    private RectTransform _contactPoint;
    private ForgeImpactLightView _impactLight;
    private float _swing = Contact;
    private float _impact = ImpactDuration;
    private EnhancePresentationPlan _last;

    // 늦은 응답이 몰려도 내려오는 망치는 처음으로 되돌리지 않는다. 같은 요청의 재전송도 다시 치지 않는다.
    public static bool StartsSwing(EnhancePresentationPlan plan, EnhancePresentationPlan last, float swing)
    {
        return !plan.IsSameRequest(last) && (plan.Result.IsFinal || swing >= Contact);
    }

    private void Strike(EnhancePresentationPlan plan)
    {
        bool starts = StartsSwing(plan, _last, _swing);
        _last = plan;
        if (!starts)
        {
            return;
        }

        _forgeStageView.Strike();
        if (_gameFeelArt == null || !isActiveAndEnabled)
        {
            return;
        }
        if (plan.Result.IsFinal || !_forgeStageView.isActiveAndEnabled)
        {
            ResetImpact();
            return;
        }
        if (_contactPoint == null)
        {
            var sparks = _forgeStageView.GetComponentInChildren<ForgeSparkView>(true);
            _contactPoint = sparks != null ? sparks.rectTransform : null;
        }
        if (_impactLight == null)
        {
            _impactLight = _forgeStageView.GetComponent<ForgeImpactLightView>();
        }
        _swing = 0;
    }

    private void Update()
    {
        if (_swing >= Contact && _impact >= ImpactDuration)
        {
            return;
        }
        if (_forgeStageView == null || !_forgeStageView.isActiveAndEnabled)
        {
            ResetImpact();
            return;
        }
        if (Application.isFocused)
        {
            Advance(Mathf.Min(Time.deltaTime, 0.1f));
        }
    }

    private void Advance(float delta)
    {
        _impact += delta;
        if (_swing < Contact)
        {
            _swing += delta;
            if (_swing >= Contact)
            {
                _impact = _swing - Contact;
            }
        }
        if (_impact >= ImpactDuration || _gameFeelArt == null)
        {
            HideImpact();
            return;
        }
        float fade = 1 - _impact / ImpactDuration;
        if (_impactLight != null)
        {
            _impactLight.Draw(fade);
        }
        _rays.Draw(_contactPoint, _gameFeelArt.Find("FX16"), _impact, fade);
        _burst.Draw(_contactPoint, _gameFeelArt.Find("FX15"), _impact, fade);
        _dust.Draw(_contactPoint, _gameFeelArt.Find("FX17"), _impact, fade);
        _sparks.Draw(_contactPoint, _gameFeelArt.Find("SS05"), _impact);
    }

    private void OnDisable() => ResetImpact();

    private void ResetImpact()
    {
        _last = null;
        _swing = Contact;
        _impact = ImpactDuration;
        if (_forgeStageView != null)
        {
            _forgeStageView.CancelStrike();
        }
        HideImpact();
    }

    private void HideImpact()
    {
        _burst.Hide();
        _rays.Hide();
        _dust.Hide();
        _sparks.Hide();
        if (_impactLight != null)
        {
            _impactLight.Draw(0);
        }
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            _playEnhanceEffectUseCase.StrikeRequested -= Strike;
            _playEnhanceEffectUseCase.Cancelled -= ResetImpact;
        }
    }
}
