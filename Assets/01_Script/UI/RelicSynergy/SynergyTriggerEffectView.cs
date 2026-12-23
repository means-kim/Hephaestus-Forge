using UnityEngine;

public class SynergyTriggerEffectView : MonoBehaviour
{
    [SerializeField] private SynergyBadgeView _badge;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private RectTransform _motion;

    [SerializeField] private Animator _motionLayer;
    [SerializeField] private CanvasGroup[] _rebirthStages;

    private bool _rebirth;
    private Vector2 _origin;

    public static bool CanShowRebirth(EnhanceResultDto result)
    {
        if (result == null || !result.IsDestroyed)
        {
            return false;
        }
        return result.Protection == null && result.InheritedLevel.HasValue;
    }

    public static float StageVisibility(int index, float time)
    {
        float start = index * 0.17f;
        return Mathf.InverseLerp(start, start + 0.12f, time)
            * (1f - Mathf.InverseLerp(start + 0.21f, start + 0.32f, time));
    }

    private Vector3 _rest;
    private float _remaining;

    private void Awake()
    {
        if (_motion == null || _group == null)
        {
            return;
        }
        _origin = _motion.anchoredPosition;
        _rest = _motion.localScale;
        _group.blocksRaycasts = false;
        ResetPose();
    }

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
        if (rule == null)
        {
            return;
        }

        bool rebirth = rule.SynergyId == "S05";
        if (rebirth && !CanShowRebirth(result))
        {
            return;
        }
        ResetPose();
        _rebirth = rebirth;

        string detail = rule.SynergyId switch
        {
            "S05" => $"계승 +{result.InheritedLevel}",
            "S06" when result != null => $"{result.NewCombo} 콤보 유지",
            _ => "발동!"
        };
        _badge.Show(catalog, rule, false, detail);
        if (HasMotion())
        {
            int state = Animator.StringToHash(rule.SynergyId);
            if (_motionLayer.HasState(0, state))
            {
                _motionLayer.Play(state, 0, 0f);
            }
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

        _remaining = Mathf.Max(0f, _remaining - Time.unscaledDeltaTime / (_rebirth ? 0.8f : 0.45f));
        float t = 1f - _remaining;
        if (_rebirth)
        {
            DrawStages(t);
        }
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

    // 잔불, 파편 수렴, 회오리, 날개, 실루엣은 기존 파괴 구간에 겹친다.
    private void DrawStages(float t)
    {
        if (_rebirthStages == null)
        {
            return;
        }
        for (int i = 0; i < Mathf.Min(5, _rebirthStages.Length); i++)
        {
            var stage = _rebirthStages[i];
            if (stage != null)
            {
                stage.blocksRaycasts = false;
                stage.alpha = StageVisibility(i, t);
            }
        }
    }

    private void OnDisable() => ResetPose();

    private void ResetPose()
    {
        _remaining = 0;
        DrawStages(0f);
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
