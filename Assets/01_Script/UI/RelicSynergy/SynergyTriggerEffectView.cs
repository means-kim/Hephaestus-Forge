using UnityEngine;
using UnityEngine.UI;

public class SynergyTriggerEffectView : MonoBehaviour
{
    [SerializeField] private SynergyBadgeView _badge;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private RectTransform _motion;

    [SerializeField] private Animator _motionLayer;
    [SerializeField] private CanvasGroup[] _rebirthStages;
    [SerializeField] private Accent[] _accents = System.Array.Empty<Accent>();

    // 전용 클립이 없는 경우에만 지정된 UI 그림을 움직인다.
    [System.Serializable]
    private sealed class Accent
    {
        public string Id;
        public Image[] Parts;
    }

    private Accent _active;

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

        _remaining = Mathf.Max(0f, _remaining - Time.unscaledDeltaTime / (_rebirth ? 0.8f : 0.45f));
        float t = 1f - _remaining;
        if (_rebirth)
        {
            DrawStages(t);
        }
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

    // 각 부분은 중앙 앵커를 사용한다. 첫 칸은 대표 그림, 나머지는 좌우 한 쌍씩이다.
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
                    if (i > 0)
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
            rect.anchoredPosition = position;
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

    internal void CancelPlayback() => ResetPose();

    private void ResetPose()
    {
        _remaining = 0;
        ClearAccents();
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
