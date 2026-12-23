using Cysharp.Threading.Tasks;
using UnityEngine;

// 팔린 장비 자리에서 금화가 골드 표시로 날아가는 연출을 재생한다.
public class SellEffectView : MonoBehaviour
{
    // 원문 §12.3의 금화 이동 구간(전체 0.2초 중 0.03~0.18초)
    private const float MoveStart = 0.15f;
    private const float MoveEnd = 0.9f;
    // 금화마다 출발을 조금씩 늦추는 비율과 처음 퍼지는 거리
    private const float Stagger = 0.4f;
    private const float Spread = 90f;

    [SerializeField] private RectTransform[] _coins;
    [SerializeField] private Transform _equipment;
    [SerializeField] private RectTransform _goldIcon;
    [SerializeField] private AudioSource _sound;

    private PlaySaleEffectUseCase _playSaleEffectUseCase;

    private int _playCount;

    public void Initialize(PlaySaleEffectUseCase playSaleEffectUseCase)
    {
        if (_playSaleEffectUseCase != null)
        {
            StopPlayback();
            Unsubscribe();
        }

        _playSaleEffectUseCase = playSaleEffectUseCase;
        _playSaleEffectUseCase.Requested += PlayAsync;
        ShowCoins(false);
    }

    private void OnDisable()
    {
        if (_playSaleEffectUseCase != null)
        {
            StopPlayback();
        }
    }

    private void StopPlayback()
    {
        _playCount++;
        if (_sound != null)
        {
            _sound.Stop();
        }
        ShowCoins(false);
    }

    private void OnDestroy() => Unsubscribe();

    private void Unsubscribe()
    {
        if (_playSaleEffectUseCase != null)
        {
            _playSaleEffectUseCase.Requested -= PlayAsync;
        }
    }

    private async UniTask PlayAsync(SaleSummary summary)
    {
        // 무상 판매에는 금화가 없다.
        if (!isActiveAndEnabled || summary.Gold <= 0)
        {
            return;
        }

        int playId = ++_playCount;
        float seconds = _playSaleEffectUseCase.Duration;
        Vector3 start = Camera.main.WorldToScreenPoint(_equipment.position);
        // 도착점이 연결되지 않아도 확정된 판매의 소리와 입력 대기는 유지한다.
        ShowCoins(_goldIcon != null);
        _sound.Play();
        for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            Pose(start, Mathf.InverseLerp(MoveStart, MoveEnd, elapsed / seconds));
            await UniTask.Yield(destroyCancellationToken);
            if (playId != _playCount)
            {
                return;
            }
        }

        ShowCoins(false);
    }

    private void Pose(Vector3 start, float progress)
    {
        if (_goldIcon == null)
        {
            return;
        }

        for (int i = 0; i < _coins.Length; i++)
        {
            float delay = Stagger * i / _coins.Length;
            float move = Mathf.Clamp01((progress - delay) / (1 - Stagger));
            float angle = 2 * Mathf.PI * i / _coins.Length;
            Vector3 scatter = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * (Spread * transform.lossyScale.x);
            _coins[i].position = Vector3.Lerp(start + scatter, _goldIcon.position, move * move);
        }
    }

    private void ShowCoins(bool isShown)
    {
        foreach (RectTransform coin in _coins ?? System.Array.Empty<RectTransform>())
        {
            if (coin != null)
            {
                coin.gameObject.SetActive(isShown);
            }
        }
    }
}
