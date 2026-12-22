using System;

// 서버의 재화 변동 결과와 부족 상황을 알림과 연출 요청으로 바꾼다.
public class ShowCurrencyChangesUseCase
{
    private readonly CurrencyManager _currencyManager;
    private long _etherShortageCost;

    public ShowCurrencyChangesUseCase(CurrencyManager currencyManager)
    {
        _currencyManager = currencyManager;
        _currencyManager.Changed += CheckShortage;
    }

    public event Action<CurrencyNotice> NoticeRequested;

    public event Action<CurrencyType> ShortageResolved;

    public event Action GoldSpent;

    public float NoticeDuration => _currencyManager.Config.NoticeDuration;

    // CurrencyManager에 최신 상태를 적용한 뒤 부른다.
    public void Execute(params CurrencyChangeDto[] changes)
    {
        foreach (CurrencyChangeDto dto in changes)
        {
            Show(new CurrencyChange(dto));
        }
    }

    // 비용이 모자라 요청을 보내지 않았거나 서버가 거절했을 때 부른다.
    public void NotifyShortage(CurrencyType type, long cost)
    {
        bool isGold = type == CurrencyType.Gold;
        if (!isGold)
        {
            _etherShortageCost = cost;
        }

        NoticeRequested?.Invoke(new CurrencyNotice(
            isGold ? CurrencyNoticeType.GoldInsufficient : CurrencyNoticeType.EtherInsufficient));
    }

    private void Show(CurrencyChange change)
    {
        bool isGold = change.Type == CurrencyType.Gold;
        if (change.Current < change.Previous)
        {
            if (isGold)
            {
                GoldSpent?.Invoke();
            }

            return;
        }

        long max = isGold ? _currencyManager.Config.MaxGold : _currencyManager.Config.MaxEther;
        // 0을 받은 결과로는 알리지 않는다. 초과가 없어도 상한에 닿으면 알린다.
        if (change.Requested > 0 && change.Current == max)
        {
            NoticeRequested?.Invoke(new CurrencyNotice(
                isGold ? CurrencyNoticeType.GoldOverflow : CurrencyNoticeType.EtherOverflow, change.Overflow));
        }
    }

    // 골드는 강화에만 쓰므로 다음 강화를 할 수 있으면 부족이 풀린 것으로 본다.
    private void CheckShortage()
    {
        if (_currencyManager.GoldState != GoldState.Insufficient)
        {
            ShortageResolved?.Invoke(CurrencyType.Gold);
        }

        if (_currencyManager.CanSpend(CurrencyType.Ether, _etherShortageCost))
        {
            ShortageResolved?.Invoke(CurrencyType.Ether);
        }
    }
}
