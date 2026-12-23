using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 재화 표시 옆에 알림을 보여 주고 시간이 지나면 지운다.
public class CurrencyNoticeView : MonoBehaviour
{
    [SerializeField] private TMP_Text _noticeText;
    [SerializeField] private Image _goldIcon;
    [SerializeField] private Image _etherIcon;
    [SerializeField] private Image _etherTrail;

    private readonly CurrencyMotion[] _motions = new CurrencyMotion[4];

    private CurrencyNoticePolicy _policy = new CurrencyNoticePolicy();
    private ShowCurrencyChangesUseCase _showCurrencyChangesUseCase;

    public void Initialize(ShowCurrencyChangesUseCase showCurrencyChangesUseCase)
    {
        if (_showCurrencyChangesUseCase == showCurrencyChangesUseCase)
        {
            return;
        }

        Unsubscribe();
        Clear();
        _showCurrencyChangesUseCase = showCurrencyChangesUseCase;
        if (isActiveAndEnabled)
        {
            Subscribe();
        }
    }

    private void OnEnable()
    {
        if (_showCurrencyChangesUseCase != null)
        {
            Subscribe();
        }
    }

    private void Subscribe()
    {
        Unsubscribe();
        _showCurrencyChangesUseCase.NoticeRequested += Show;
        _showCurrencyChangesUseCase.MotionRequested += Play;
        _showCurrencyChangesUseCase.ShortageResolved += ClearShortage;
    }

    private void OnDisable()
    {
        Unsubscribe();
        Clear();
    }

    private void Clear()
    {
        if (_etherTrail != null)
        {
            _etherTrail.enabled = false;
        }
        foreach (var motion in _motions)
        {
            motion?.Clear();
        }
        _policy = new CurrencyNoticePolicy();
        Refresh();
    }

    private void Update()
    {
        foreach (var motion in _motions)
        {
            motion?.Tick(Time.unscaledDeltaTime);
        }
        if (_policy.Tick(Time.unscaledDeltaTime))
        {
            Refresh();
        }
    }

    private void Unsubscribe()
    {
        if (_showCurrencyChangesUseCase != null)
        {
            _showCurrencyChangesUseCase.NoticeRequested -= Show;
            _showCurrencyChangesUseCase.MotionRequested -= Play;
            _showCurrencyChangesUseCase.ShortageResolved -= ClearShortage;
        }
    }

    private void Play(CurrencyChange change)
    {
        bool gold = change.Type == CurrencyType.Gold;
        var icon = gold ? _goldIcon : _etherIcon;
        if (icon == null || _noticeText == null)
        {
            return;
        }

        // 강화 비용과 대성공 환급은 같은 응답에서도 각각 보인다.
        int index = (gold ? 0 : 2) + (change.Current < change.Previous ? 1 : 0);
        _motions[index] ??= new CurrencyMotion(transform, icon, _noticeText.font, index == 2 ? _etherTrail : null);
        _motions[index].Play(change);
    }

    private void Show(CurrencyNotice notice)
    {
        _policy.Show(notice, _showCurrencyChangesUseCase.NoticeDuration);
        Refresh();
    }

    private void ClearShortage(CurrencyType currency)
    {
        if (_policy.ClearShortage(currency))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        if (_noticeText != null)
        {
            _noticeText.text = string.Join("\n", _policy.Notices.Select(CurrencyMessage.Get));
        }
    }
}
