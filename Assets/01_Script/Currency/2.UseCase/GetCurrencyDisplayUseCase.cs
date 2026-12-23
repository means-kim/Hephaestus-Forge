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

    // 첫 응답이 화면 연결보다 먼저 온 경우에만 현재 잔액을 바로 표시한다.
    public bool TryGetCurrent(out CurrencyDisplay display)
    {
        display = _currencyManager.Balance == null ? null : Execute();
        return display != null;
    }

    public CurrencyDisplay Execute()
    {
        return new CurrencyDisplay(_currencyManager.Balance, _currencyManager.GoldState);
    }

    private void Notify()
    {
        Changed?.Invoke(Execute());
    }
}
