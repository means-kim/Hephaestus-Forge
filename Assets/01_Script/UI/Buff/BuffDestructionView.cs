using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuffDestructionView : MonoBehaviour
{
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;
    private readonly ForgeArtLayer _cracks = new();
    private readonly ForgeArtLayer _shatter = new();
    private readonly ForgeArtLayer _whirl = new();
    private readonly ForgeArtLayer _wings = new();

    [SerializeField] private CanvasGroup _shade;
    [SerializeField] private CanvasGroup _crack;
    [SerializeField] private CanvasGroup _beam;
    [SerializeField] private CanvasGroup _circle;
    [SerializeField] private CanvasGroup _fire;
    [SerializeField] private Image[] _shards;
    [SerializeField] private TMP_Text _message;
    [SerializeField] private TMP_Text _inheritance;
    [SerializeField] private Image _replacement;
    [SerializeField] private AudioSource _ambient;
    [SerializeField] private AudioSource _blessing;
    [SerializeField] private SpriteRenderer _activeBlade;
    [SerializeField] private Image[] _maskedPieces;
    [SerializeField] private CanvasGroup _smoke;
    // 잔불, 파편 수렴, 회오리, 날개 순서. 승인된 레이어가 없으면 기존 검만 표시한다.
    [SerializeField] private CanvasGroup[] _rebirth;
    private Color _bladeColor;
    private Sprite _brokenBlade;
    private float _volume;

    // 상태 반영 뒤에는 이미 새 검이므로 타격을 시작할 때 원본을 보존한다.
    public void CaptureBlade()
    {
        _brokenBlade = _activeBlade != null ? _activeBlade.sprite : null;
    }

    private void DrawPieces(float progress, float alpha)
    {
        for (int i = 0; i < (_maskedPieces?.Length ?? 0); i++)
        {
            Image piece = _maskedPieces[i];
            if (piece == null)
            {
                continue;
            }

            piece.enabled = _brokenBlade != null && alpha > 0;
            if (!piece.enabled)
            {
                continue;
            }

            piece.sprite = _brokenBlade;
            piece.canvasRenderer.SetAlpha(alpha);
            float side = i % 2 == 0 ? 1 : -1;
            float distance = piece.rectTransform.rect.width * progress;
            // 각 마스크 안의 검 조각을 중심에서 벌려 중력 방향으로 떨어뜨린다.
            RectTransform mask = (RectTransform)piece.transform.parent;
            mask.anchoredPosition = new Vector2(side * distance * 0.5f, distance * (0.3f - progress));
            mask.localRotation = Quaternion.Euler(0, 0, side * progress * 90);
        }
    }
    private bool _played;
    public bool HasBlessingTail => _played && !gameObject.activeSelf;

    public void Begin(Sprite replacement, string inheritance)
    {
        if (_ambient != null)
        {
            _volume = _ambient.volume;
        }
        _bladeColor = _replacement.color;
        _replacement.sprite = replacement;
        _inheritance.text = inheritance ?? "";
        _message.text = "신들의 축복\n강철은 부서졌으나,\n그대의 의지는 꺾이지 않았다.";
        StopBlessing();
        gameObject.SetActive(true);
    }

    public void HideBlessing()
    {
        _message.alpha = _beam.alpha = _circle.alpha = 0;
        StopBlessing();
    }

    public void StopBlessing()
    {
        if (_played && _blessing != null)
        {
            _blessing.Stop();
        }
        _played = false;
    }

    public void Draw(BuffEffectPlan plan, float t, bool skipped = false, bool debrisOnly = false)
    {
        bool special = plan.Special;
        float finish = plan.ReplacementProgress(t);
        float split = special ? Mathf.InverseLerp(0.45f, plan.Start, t) : Mathf.InverseLerp(0.18f, 0.5f, t);
        float debris = special ? Mathf.Sin(split * Mathf.PI) : Mathf.InverseLerp(0.8f, 0.7f, t);
        bool blessing = !skipped && plan.Count > 0;
        DrawPieces(split, special ? debris : Mathf.InverseLerp(0.8f, 0.7f, t));
        if (_smoke != null)
        {
            _smoke.alpha = special ? debris : Mathf.InverseLerp(0.3f, 0.5f, t) * debris;
        }
        float light = Mathf.InverseLerp(plan.Start - 0.22f, plan.Start, t) * (1 - finish);
        _shade.alpha = special ? Mathf.InverseLerp(0.2f, 0.55f, t) * (1 - finish) : 0;
        _crack.alpha = Mathf.InverseLerp(special ? 0.12f : 0, special ? 0.32f : 0.1f, t) * (1 - split);
        if (_ambient != null)
        {
            _ambient.volume = _volume * (1 - (0.8f * _shade.alpha));
        }
        for (int i = 0; i < _shards.Length; i++)
        {
            float angle = i * 2.4f;
            var shard = _shards[i];
            shard.color = new Color(1, 1, 1, split > 0 ? debris : 0);
            shard.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) - split) * (split * 320);
            shard.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * split * 110);
        }
        _beam.alpha = _circle.alpha = blessing ? light : 0;
        _beam.transform.localScale = Vector3.one * (special ? 1.8f : 1);
        _circle.transform.localRotation = Quaternion.Euler(0, 0, 120 * t);
        _message.alpha = special && blessing ? Mathf.InverseLerp(plan.Start, plan.Start + 0.15f, t) * (1 - finish) : 0;
        if (_message.alpha > 0 && !_played)
        {
            if (_blessing != null)
            {
                _blessing.Play();
            }
            _played = true;
        }
        _inheritance.alpha = light;
        for (int i = 0; i < (_rebirth?.Length ?? 0); i++)
        {
            CanvasGroup layer = _rebirth[i];
            if (layer != null)
            {
                layer.blocksRaycasts = false;
                layer.alpha = plan.RebirthAlpha(i, t);
            }
        }
        DrawArt(plan, t);
        if (debrisOnly)
        {
            _inheritance.alpha = _fire.alpha = 0;
            _replacement.enabled = false;
            return;
        }
        _replacement.enabled = _replacement.sprite != null && finish > 0;
        _replacement.color = plan.HasInheritance ? Color.Lerp(Color.black, _bladeColor, finish) : _bladeColor;
        _replacement.rectTransform.anchoredPosition = Vector2.up * (210 * (1 - (finish * finish)));
        _fire.alpha = Mathf.InverseLerp(0.5f, 1, finish);
    }

    private void DrawArt(BuffEffectPlan plan, float t)
    {
        if (_gameFeelArt == null || !plan.Destroyed)
        {
            HideArt();
            return;
        }

        var center = (RectTransform)transform;
        _cracks.Draw(center, _gameFeelArt.Find("SS07"), t - (plan.Special ? 0.12f : 0), _crack.alpha);
        _shatter.Draw(center, _gameFeelArt.Find("SS08"), t - (plan.Special ? 0.45f : 0.18f));
        _whirl.Draw(center, _gameFeelArt.Find("SS14"), plan.RebirthElapsed(2, t), plan.RebirthAlpha(2, t));
        _wings.Draw(center, _gameFeelArt.Find("SS15"), plan.RebirthElapsed(3, t), plan.RebirthAlpha(3, t));
    }

    private void OnDisable() => HideArt();

    private void HideArt()
    {
        _cracks.Hide();
        _shatter.Hide();
        _whirl.Hide();
        _wings.Hide();
    }

    public void Close(bool completed = false)
    {
        if (_ambient != null)
        {
            _ambient.volume = _volume;
        }
        if (!completed)
        {
            StopBlessing();
        }
        else if (_played && _blessing != null && _blessing.transform.parent == transform && transform.parent != null)
        {
            // SE39(0.82초)는 표시 구간(최대 0.75초)보다 길다. 전용 음원만 같은 풀 루트에서 끝까지 재생한다.
            _blessing.transform.SetParent(transform.parent, false);
        }
        if (_replacement != null)
        {
            _replacement.color = _bladeColor;
        }
        _brokenBlade = null;
        DrawPieces(0, 0);
        gameObject.SetActive(false);
    }
}
