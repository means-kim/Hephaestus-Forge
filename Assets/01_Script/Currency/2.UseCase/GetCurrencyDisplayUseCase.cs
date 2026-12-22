using System;

// 재화 표시 값과 골드 경고 상태를 화면에 넘긴다.
public class GetCurrencyDisplayUseCase
{
    private readonly CurrencyManager _currencyManager;

    public GetCurrencyDisplayUseCase(CurrencyManager currencyManager)
    {
        _currencyManager = currencyManager;
        _currencyManager.Changed += Notify;
    }

    public event Action<CurrencyDisplay> Changed;

    public CurrencyDisplay Execute()
    {
        return new CurrencyDisplay(_currencyManager.Balance, _currencyManager.GoldState);
    }

    private void Notify()
    {
        Changed?.Invoke(Execute());
    }
}
