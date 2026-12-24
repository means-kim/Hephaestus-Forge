using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StorageSlotView : MonoBehaviour
{
    [SerializeField] private Button _button;
    [SerializeField] private Image _icon;
    [SerializeField] private Image _frame;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private GameObject _highlight;
    [SerializeField] private GameObject _check;
    private bool _arriving;
    private int _version;
    private Vector3 _scale;
    private bool _playing;
    private bool _glowing;

    internal void SetArriving(bool arriving)
    {
        _arriving = arriving;
        if (_icon != null)
        {
            _icon.enabled = !arriving && _icon.sprite != null;
        }
        if (_label != null)
        {
            _label.enabled = !arriving;
        }
    }

    public void Initialize(int index, Action<int> click)
    {
        _button.onClick.AddListener(() => click(index));
    }

    // 상세·만석 창의 긴 이름은 번호와 한 줄에 들어가지 않으므로 아래 줄에 따로 쓴다.
    public static string SlotLabel(int index, EquipmentDisplay item, bool compact)
    {
        if (item == null)
        {
            return $"{index + 1}  빈칸";
        }
        return compact ? $"{index + 1}  +{item.Level}" : $"{index + 1}  +{item.Level}\n{item.Name}";
    }

    // 상세 창은 고른 장비의 이름을 아래에 크게 쓰므로 칸에는 단계만 보인다. 빈칸은 배경만 보인다.
    public static string LevelLabel(EquipmentDisplay item) => item == null ? "" : $"+{item.Level}";

    public void Render(int index, EquipmentDisplay item, bool selected, Func<string, Sprite> sprite,
        bool selection = false, bool compact = false, bool levelOnly = false)
    {
        _icon.sprite = item == null ? null : sprite(item.AssetKey);
        _icon.enabled = !_arriving && _icon.sprite != null;
        _label.text = levelOnly ? LevelLabel(item) : SlotLabel(index, item, compact);
        _frame.color = item != null && ColorUtility.TryParseHtmlString(item.GradeColorHex, out Color color)
            ? color : Color.white;
        _highlight.SetActive(selected);
        if (_check != null)
        {
            _check.SetActive(selection && selected);
        }
    }

    // 보관은 도착할 때 슬롯이 튀며 테두리가 빛난다. 교체는 모루 쪽 반동만 있으므로 슬롯을 움직이지 않는다.
    public async UniTask PlayAsync(float duration, float impact = 0, Action onImpact = null,
        bool bounce = true, bool glow = false)
    {
        StopBounce();
        _scale = transform.localScale;
        _playing = true;
        int version = _version;
        float start = impact < duration ? impact : duration - 0.08f;
        try
        {
            for (float time = 0; time < duration && version == _version; time += Time.unscaledDeltaTime)
            {
                if (time >= impact && onImpact != null)
                {
                    onImpact();
                    onImpact = null;
                    if (glow)
                    {
                        _glowing = true;
                        _highlight.SetActive(true);
                    }
                }
                if (bounce)
                {
                    float t = Mathf.Clamp01((time - start) / (duration - start));
                    transform.localScale = _scale * (1f + 0.12f * Mathf.Sin(Mathf.PI * t));
                }
                await UniTask.Yield(destroyCancellationToken);
            }
            // 마지막 프레임이 도착 시점을 건너뛰어도 시간을 늘리지 않는다.
            if (version == _version && this != null)
            {
                onImpact?.Invoke();
            }
        }
        finally
        {
            if (this != null && version == _version)
            {
                StopBounce();
            }
        }
    }

    internal void StopBounce()
    {
        _version++;
        if (_playing)
        {
            transform.localScale = _scale;
            _playing = false;
        }
        if (_glowing)
        {
            _glowing = false;
            _highlight.SetActive(false);
        }
    }

    internal void ClearHighlight()
    {
        if (_highlight != null)
        {
            _highlight.SetActive(false);
        }
    }

    private void OnDisable() => StopBounce();
}
