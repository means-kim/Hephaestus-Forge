using System.Linq;
using TMPro;
using UnityEngine;

// 재화 표시 옆에 알림을 보여 주고 시간이 지나면 지운다.
public class CurrencyNoticeView : MonoBehaviour
{
    [SerializeField] private TMP_Text _noticeText;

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
        _showCurrencyChangesUseCase.ShortageResolved += ClearShortage;
    }

    private void OnDisable()
    {
        Unsubscribe();
        Clear();
    }

    private void Clear()
    {
        _policy = new CurrencyNoticePolicy();
        Refresh();
    }

    private void Update()
    {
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
            _showCurrencyChangesUseCase.ShortageResolved -= ClearShortage;
        }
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
