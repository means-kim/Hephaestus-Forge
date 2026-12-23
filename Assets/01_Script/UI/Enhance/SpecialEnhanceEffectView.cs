using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 처음 도전하는 10단위 구간에서 화면을 어둡게 하고 빛기둥을 세운다.
public class SpecialEnhanceEffectView : MonoBehaviour
{
    private const float VignetteAlpha = 0.85f;
    // 빛기둥 뒤의 장비가 보이게 한다.
    private const float BeamAlpha = 0.35f;

    [SerializeField] private Image _vignette;
    [SerializeField] private Image _beam;
    [SerializeField] private TMP_Text _levelText;

    private PlayEnhanceEffectUseCase _playEnhanceEffectUseCase;
    private int _playCount;

    public void Initialize(PlayEnhanceEffectUseCase playEnhanceEffectUseCase)
    {
        Unsubscribe();
        _playEnhanceEffectUseCase = playEnhanceEffectUseCase;
        _playEnhanceEffectUseCase.SpecialRequested += PlayAsync;
        _playEnhanceEffectUseCase.Cancelled += Cancel;
        gameObject.SetActive(false);
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playEnhanceEffectUseCase != null)
        {
            _playEnhanceEffectUseCase.SpecialRequested -= PlayAsync;
            _playEnhanceEffectUseCase.Cancelled -= Cancel;
        }
    }

    private void Cancel()
    {
        _playCount++;
        gameObject.SetActive(false);
    }

    private async UniTask PlayAsync(int level)
    {
        int playId = ++_playCount;
        float seconds = _playEnhanceEffectUseCase.SpecialSeconds;
        _levelText.text = $"+{level}";
        gameObject.SetActive(true);
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            Pose(elapsed / seconds);
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }

        gameObject.SetActive(false);
    }

    private void Pose(float progress)
    {
        float wave = Mathf.Sin(progress * Mathf.PI);
        SetAlpha(_vignette, VignetteAlpha * wave);
        SetAlpha(_beam, BeamAlpha * wave);
        _beam.rectTransform.localScale = new Vector3(Mathf.Lerp(0.2f, 1, wave), 1, 1);
        _levelText.alpha = wave;
        _levelText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, Mathf.Sqrt(progress));
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }
}
