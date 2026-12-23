using System;

// 상점, 보관함, 도감을 연 것과 닫은 것, 머문 시간을 남긴다. 상점은 사지 않고 닫은 것, 도감은 고른 카드도 남긴다.
public class RecordContentUseCase
{
    private readonly AnalyticsEventManager _eventManager;
    private readonly AnalyticsConsentManager _consentManager;
    private readonly RunManager _runManager;
    private readonly ShopManager _shopManager;
    private readonly CurrencyManager _currencyManager;
    private readonly CodexManager _codexManager;
    private readonly Func<double> _getNowMs;
    private readonly Visit _shop = new();
    private readonly Visit _storage = new();
    private readonly Visit _codex = new();
    private long _purchaseCount;

    public RecordContentUseCase(
        AnalyticsEventManager eventManager, AnalyticsConsentManager consentManager, RunManager runManager,
        ShopManager shopManager, CurrencyManager currencyManager, CodexManager codexManager, Func<double> getNowMs)
    {
        _eventManager = eventManager;
        _consentManager = consentManager;
        _runManager = runManager;
        _shopManager = shopManager;
        _currencyManager = currencyManager;
        _codexManager = codexManager;
        _getNowMs = getNowMs;
        // 프레임 사이에 책을 덮고 다시 펴도 두 방문을 구분한다.
        _codexManager.OpenChanged += UpdateCodex;
        _consentManager.Changed += Forget;
        _eventManager.ReturningToTitle += () => Update(false);
        _shopManager.StateChanged += OnShopStateChanged;
    }

    // 프레임마다 받는다. 회차에서 나오면 화면이 아직 정리되지 않았어도 닫힌 것으로 본다.
    public void Update(bool isStorageOpen)
    {
        bool isPlaying = _runManager.IsPlaying;
        UpdateShop(isPlaying && _shopManager.State != ShopState.Closed);
        UpdateStorage(isPlaying && isStorageOpen);
        UpdateCodex(_codexManager.IsOpen);
    }

    private void UpdateCodex(bool isOpen) =>
        UpdateSimple(_codex, _runManager.IsPlaying && isOpen, AnalyticsEventType.CodexOpen, AnalyticsEventType.CodexClose);

    // 보관함은 닫은 뒤에만 다시 열림을 알린다. 프레임 사이에 재진입해도 앞 방문과 나눈다.
    public void OpenStorage()
    {
        UpdateStorage(false);
        UpdateStorage(_runManager.IsPlaying);
    }

    private void UpdateStorage(bool isOpen) =>
        UpdateSimple(_storage, isOpen, AnalyticsEventType.InventoryOpen, AnalyticsEventType.InventoryClose);

    // 플레이어가 도감 카드를 직접 고를 때마다 한 건이다.
    public void ViewCodexContent(string contentId)
    {
        _eventManager.Record(AnalyticsEventType.CodexContentViewed, contentId, null, null);
    }

    // 한 프레임 안의 닫기와 재진입도 구분한다. 교체 확인과 연출은 같은 방문에 속한다.
    private void OnShopStateChanged(ShopState state)
    {
        if (_runManager.IsPlaying)
        {
            UpdateShop(state != ShopState.Closed);
        }
    }

    private void UpdateShop(bool isOpen)
    {
        if (isOpen == _shop.IsOpen)
        {
            return;
        }

        if (isOpen)
        {
            Open(_shop, AnalyticsEventType.ShopOpen, CreateShopData(null));
            _purchaseCount = _shopManager.Snapshot.PurchaseCount;
            return;
        }

        long? durationMs = Close(_shop);
        if (durationMs == null)
        {
            return;
        }

        _eventManager.Record(AnalyticsEventType.ShopClose, null, CreateShopData(durationMs), null);
        // 회차가 끊겨 닫혔으면 보낸 구매의 결과를 알 수 없으므로 사지 않았다고 적지 않는다.
        if (_runManager.IsPlaying && _shopManager.Snapshot.PurchaseCount == _purchaseCount)
        {
            _eventManager.Record(
                AnalyticsEventType.ShopExitWithoutPurchase, null, new AnalyticsEventDataDto { DurationMs = durationMs }, null);
        }
    }

    private void UpdateSimple(Visit visit, bool isOpen, string openType, string closeType)
    {
        if (isOpen == visit.IsOpen)
        {
            return;
        }

        if (isOpen)
        {
            Open(visit, openType, null);
            return;
        }

        long? durationMs = Close(visit);
        if (durationMs != null)
        {
            _eventManager.Record(closeType, null, new AnalyticsEventDataDto { DurationMs = durationMs }, null);
        }
    }

    private void Open(Visit visit, string eventType, AnalyticsEventDataDto data)
    {
        visit.IsOpen = true;
        if (_consentManager.IsCollecting)
        {
            visit.OpenedMs = _getNowMs();
            _eventManager.Record(eventType, null, data, null);
        }
    }

    // 연 것을 남기지 않았으면 null이다.
    private long? Close(Visit visit)
    {
        double? openedMs = visit.OpenedMs;
        visit.IsOpen = false;
        visit.OpenedMs = null;
        return (long?)(_getNowMs() - openedMs);
    }

    private AnalyticsEventDataDto CreateShopData(long? durationMs)
    {
        return new AnalyticsEventDataDto { DurationMs = durationMs, Ether = _currencyManager.Balance?.Ether };
    }

    // 참여하기 전에 연 화면은 닫을 때도 남기지 않는다.
    private void Forget()
    {
        _shop.OpenedMs = null;
        _storage.OpenedMs = null;
        _codex.OpenedMs = null;
        // 마지막 프레임 이후 참여 전에 연 화면은 다음 프레임에 새 방문으로 세지 않는다.
        if (_consentManager.IsCollecting)
        {
            _shop.IsOpen = _runManager.IsPlaying && _shopManager.State != ShopState.Closed;
            _codex.IsOpen = _runManager.IsPlaying && _codexManager.IsOpen;
        }
    }

    private class Visit
    {
        public bool IsOpen;
        public double? OpenedMs;
    }
}
