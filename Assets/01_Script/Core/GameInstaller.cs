using System;
using Cysharp.Threading.Tasks;
using Supabase;
using UnityEngine;

// GameScene의 객체를 만들고 연결한다.
public class GameInstaller : MonoBehaviour
{
    [SerializeField] private SignInView _signInView;
    [SerializeField] private SignUpView _signUpView;
    [SerializeField] private AccountView _accountView;
    [SerializeField] private RequestStatusView _requestStatusView;
    [SerializeField] private GoldView _goldView;
    [SerializeField] private EtherView _etherView;
    [SerializeField] private CurrencyNoticeView _currencyNoticeView;
    [SerializeField] private CurrencyResultStatsView _currencyResultStatsView;
    [SerializeField] private EquipmentView _equipmentView;
    [SerializeField] private EquipmentNameplateView _equipmentNameplateView;
    [SerializeField] private NewEquipmentEffectView _newEquipmentEffectView;
    [SerializeField] private EvolutionEffectView _evolutionEffectView;
    [SerializeField] private FinalEvolutionCinematicView _finalEvolutionCinematicView;
    [SerializeField] private ForgeStageView _forgeStageView;
    [SerializeField] private SellInputView _sellInputView;
    [SerializeField] private SellPriceView _sellPriceView;
    [SerializeField] private SellConfirmPopup _sellConfirmPopup;
    [SerializeField] private SellEffectView _sellEffectView;
    [SerializeField] private RelicBarView _relicBarView;
    [SerializeField] private RelicBarBinder _relicBarBinder;
    [SerializeField] private SynergyBinder _synergyBinder;
    [SerializeField] private BuffBarView _buffBarView;
    [SerializeField] private BuffEffectBinder _buffEffectBinder;
    [SerializeField] private RecoveryBinder _recoveryBinder;
    [SerializeField] private GameOverBinder _gameOverBinder;
    [SerializeField] private EnhanceInputView _enhanceInputView;
    [SerializeField] private HammerView _hammerView;
    [SerializeField] private EnhanceResultEffectView _enhanceResultEffectView;
    [SerializeField] private SpecialEnhanceEffectView _specialEnhanceEffectView;
    [SerializeField] private EnhanceInfoView _enhanceInfoView;
    [SerializeField] private ProbabilityDetailPopup _probabilityDetailPopup;
    [SerializeField] private TargetLevelPanel _targetLevelPanel;
    [SerializeField] private FinalEnhancePanel _finalEnhancePanel;
    [SerializeField] private TitleBinder _titleBinder;
    [SerializeField] private PlayTimeBinder _playTimeBinder;
    [SerializeField] private AnalyticsBinder _analyticsBinder;
    [SerializeField] private AnalyticsFlushBinder _analyticsFlushBinder;

    [SerializeField] private AnalyticsInputBinder _analyticsInputBinder;
    [SerializeField] private AnalyticsScreenBinder _analyticsScreenBinder;

    // 화면 프리팹을 배치하기 전에는 비어 있다. 비어 있으면 회차가 끝난 뒤 타이틀로 나간다.
    [SerializeField] private RunResultBinder _runResultBinder;
    [SerializeField] private EndingBinder _endingBinder;

    private void Awake()
    {
        // Repository
        Client client = SupabaseClientFactory.Create();
        var authRepository = new AuthRepository(client);
        var playerRepository = new PlayerRepository(client);
        var masterDataRepository = new MasterDataRepository(client);
        var gameRpcRepository = new GameRpcRepository(client);

        // Manager
        var requestStatusManager = new RequestStatusManager();
        var requestManager = new RequestManager(requestStatusManager);
        var authManager = new AuthManager(authRepository, playerRepository, requestManager);
        // RunManager가 회차에 들어갈 때 회차의 버전으로 불러온다.
        var masterDataManager = new MasterDataManager(masterDataRepository, authManager, requestManager);
        // 게임 상태를 바꾸는 기능의 UseCase는 모두 이 객체로 요청을 보낸다.
        var runVersion = new RunVersion();
        var gameRequestManager = new GameRequestManager(gameRpcRepository, authManager, requestManager, runVersion);
        var currencyManager = new CurrencyManager(masterDataManager);
        var equipmentManager = new EquipmentManager(masterDataManager);
        var relicManager = new RelicManager(masterDataManager, gameRequestManager, requestStatusManager);
        var synergyManager = new SynergyManager(masterDataManager, relicManager);
        Func<double> getNowMs = () => Time.realtimeSinceStartupAsDouble * 1000;
        var buffManager = new BuffManager(requestStatusManager, new BuffTimer(getNowMs));
        var shopManager = new ShopManager(
            new ShopRepository(gameRequestManager), masterDataManager, requestStatusManager,
            currencyManager, relicManager, synergyManager, buffManager);
        var runStateManager = new RunStateManager(
            currencyManager, equipmentManager, relicManager, synergyManager, buffManager, shopManager);
        var sellManager = new SellManager(
            new SellRepository(gameRequestManager), masterDataManager, requestStatusManager, currencyManager,
            equipmentManager, relicManager, buffManager, shopManager, runStateManager);
        var enhanceManager = new EnhanceManager(
            new EnhanceRepository(gameRequestManager), masterDataManager, gameRequestManager, requestStatusManager,
            currencyManager, equipmentManager, buffManager, sellManager, runStateManager, getNowMs);
        var runManager = new RunManager(
            new RunRepository(gameRequestManager), runVersion, masterDataManager, gameRequestManager, requestStatusManager,
            buffManager, enhanceManager, runStateManager);
        var playTimeManager = new PlayTimeManager(
            new PlayStateRepository(gameRequestManager), runManager, buffManager, requestStatusManager,
            new PausableClock(getNowMs));
        var gameFlowManager = new GameFlowManager(
            new GameFlowRepository(gameRequestManager), gameRequestManager, runManager, runStateManager, requestStatusManager);
        var runResultManager = new RunResultManager();
        var runResultChoiceManager = new RunResultChoiceManager(
            runResultManager, runManager, runVersion, new GameFlowRepository(gameRequestManager), entry => entry.RunResult);
        var endingProgressManager = new EndingProgressManager(
            runResultManager, new EndingProgressRepository(gameRequestManager));
        bool hasResultScreens = _runResultBinder != null && _endingBinder != null;
        if (hasResultScreens)
        {
            // Left를 화면보다 먼저 받도록 여기서 만든다.
            new RunEndManager(gameRequestManager, runManager, runResultManager);
        }

        // 게임 요청과 줄을 나눠 보내므로 분석이 느리거나 실패해도 게임을 막지 않는다.
        var analyticsRepository = new AnalyticsRepository(gameRpcRepository, authManager);
        var analyticsRequestManager = new AnalyticsRequestManager(delay => UniTask.Delay(delay, DelayType.Realtime));
        var analyticsConsentManager = new AnalyticsConsentManager(
            analyticsRepository, analyticsRequestManager, () => authManager.Player);
        var analyticsEventManager = new AnalyticsEventManager(
            analyticsRepository, analyticsRequestManager, analyticsConsentManager,
            () => runManager.IsPlaying ? new AnalyticsRunContext(runManager.Run.RunId, playTimeManager.Current) : null,
            () => DateTime.UtcNow);
        var analyticsNetworkManager = new AnalyticsNetworkManager(
            analyticsEventManager, analyticsConsentManager, requestStatusManager, getNowMs, () => DateTime.UtcNow);
        gameRequestManager.AttemptStarted = analyticsNetworkManager.StartAttempt;
        authManager.SessionRefreshed += analyticsNetworkManager.RecordSessionRefreshed;

        // UseCase
        var requestStatusUseCase = new RequestStatusUseCase(requestStatusManager);
        var signInUseCase = new SignInUseCase(authManager);
        var signUpUseCase = new SignUpUseCase(authManager);
        var signOutUseCase = new SignOutUseCase(authManager);
        var getCurrencyDisplayUseCase = new GetCurrencyDisplayUseCase(currencyManager);
        var showCurrencyChangesUseCase = new ShowCurrencyChangesUseCase(currencyManager);
        var getRunCurrencyStatisticsUseCase = new GetRunCurrencyStatisticsUseCase(currencyManager);
        var getActiveEquipmentDisplayUseCase = new GetActiveEquipmentDisplayUseCase(equipmentManager);
        var playEquipmentEffectUseCase = new PlayEquipmentEffectUseCase(equipmentManager);
        var moveRelicUseCase = new MoveRelicUseCase(relicManager);
        var getRelicMovePreviewUseCase = new GetRelicMovePreviewUseCase(relicManager);
        var getRelicReplacePreviewUseCase = new GetRelicReplacePreviewUseCase(relicManager);
        var getRelicSummaryUseCase = new GetRelicSummaryUseCase(relicManager);
        var getRelicInfoUseCase = new GetRelicInfoUseCase(masterDataManager, synergyManager);
        var getSynergyStatusUseCase = new GetSynergyStatusUseCase(synergyManager);
        var getSynergyCandidatesUseCase = new GetSynergyCandidatesUseCase(synergyManager);
        var previewSynergyChangeUseCase = new PreviewSynergyChangeUseCase(synergyManager);
        var getSynergyInfoUseCase = new GetSynergyInfoUseCase(masterDataManager);
        var buffUseCase = new BuffUseCase(buffManager);
        var getBuffInfoUseCase = new GetBuffInfoUseCase(masterDataManager);
        // 상점 화면 프리팹을 만들면 ShopPopupView.Bind에 넘긴다.
        var openShopUseCase = new OpenShopUseCase(shopManager);
        var getShopViewUseCase = new GetShopViewUseCase(
            shopManager, getSynergyCandidatesUseCase, previewSynergyChangeUseCase);
        var refreshShopUseCase = new RefreshShopUseCase(shopManager);
        var purchaseRelicUseCase = new PurchaseRelicUseCase(shopManager);
        var toggleShopLockUseCase = new ToggleShopLockUseCase(shopManager);
        var playSaleEffectUseCase = new PlaySaleEffectUseCase(
            sellManager, showCurrencyChangesUseCase, playEquipmentEffectUseCase);
        var getSalePreviewUseCase = new GetSalePreviewUseCase(sellManager, equipmentManager, currencyManager);
        var sellActiveEquipmentUseCase = new SellActiveEquipmentUseCase(
            sellManager, equipmentManager, playSaleEffectUseCase);
        // 보관함 화면(STO)을 만들면 아래 두 객체를 넘긴다.
        var sellStoredEquipmentUseCase = new SellStoredEquipmentUseCase(
            sellManager, equipmentManager, playSaleEffectUseCase);
        var bulkSellUseCase = new BulkSellUseCase(sellManager, equipmentManager, playSaleEffectUseCase);
        var playEnhanceEffectUseCase = new PlayEnhanceEffectUseCase(
            enhanceManager, currencyManager, sellManager, showCurrencyChangesUseCase, playEquipmentEffectUseCase,
            playSaleEffectUseCase);
        var enhanceUseCase = new EnhanceUseCase(
            enhanceManager, playTimeManager, playEnhanceEffectUseCase, showCurrencyChangesUseCase);
        var finalEnhanceUseCase = new FinalEnhanceUseCase(
            enhanceManager, playTimeManager, runManager, playEnhanceEffectUseCase);
        var setEnhanceTargetUseCase = new SetEnhanceTargetUseCase(enhanceManager);
        var getEnhanceDisplayUseCase = new GetEnhanceDisplayUseCase(enhanceManager);
        var getForgeStageUseCase = new GetForgeStageUseCase(runStateManager);
        var leaveRunUseCase = new LeaveRunUseCase(runManager);
        var getRecoveryUseCase = new GetRecoveryUseCase(gameFlowManager);
        var abandonRunUseCase = new AbandonRunUseCase(gameFlowManager, playTimeManager);
        var playGameOverUseCase = new PlayGameOverUseCase(gameFlowManager, runStateManager);
        var getRunResultUseCase = new GetRunResultUseCase(runResultManager);
        var checkRunUseCase = new CheckRunUseCase(runManager, hasResultScreens ? runResultChoiceManager : null);
        var watchRunUseCase = new WatchRunUseCase(runManager, runResultManager, authManager, gameRequestManager);
        // 상점 화면을 연결할 때 넘긴다.
        var checkLastChanceUseCase = new CheckLastChanceUseCase(gameFlowManager);
        var recordFinalChargeUseCase = new RecordFinalChargeUseCase(analyticsEventManager, enhanceManager, getNowMs);

        // UI
        _requestStatusView.Initialize(requestStatusUseCase);
        _signInView.Initialize(signInUseCase);
        _signUpView.Initialize(signUpUseCase);
        _accountView.Initialize(signOutUseCase);
        _goldView.Initialize(getCurrencyDisplayUseCase, showCurrencyChangesUseCase);
        _etherView.Initialize(getCurrencyDisplayUseCase);
        _currencyNoticeView.Initialize(showCurrencyChangesUseCase);
        _currencyResultStatsView.Initialize(getRunCurrencyStatisticsUseCase);
        _equipmentView.Initialize(getActiveEquipmentDisplayUseCase);
        _equipmentNameplateView.Initialize(getActiveEquipmentDisplayUseCase);
        _newEquipmentEffectView.Initialize(playEquipmentEffectUseCase);
        _evolutionEffectView.Initialize(playEquipmentEffectUseCase);
        _finalEvolutionCinematicView.Initialize(playEquipmentEffectUseCase);
        _forgeStageView.ShowStage(1);
        getForgeStageUseCase.Changed += _forgeStageView.ShowStage;
        _sellInputView.Initialize(sellActiveEquipmentUseCase);
        _sellPriceView.Initialize(getSalePreviewUseCase);
        _sellConfirmPopup.Initialize();
        _sellEffectView.Initialize(playSaleEffectUseCase);
        _relicBarView.Initialize(
            requestStatusManager, moveRelicUseCase, getRelicMovePreviewUseCase, getRelicSummaryUseCase,
            _relicBarBinder.OpenAction, getRelicInfoUseCase.GetRelic, getRelicInfoUseCase.GetGrade,
            getRelicInfoUseCase.GetActiveSynergies);
        _relicBarBinder.Initialize(
            getSalePreviewUseCase, getShopViewUseCase, getEnhanceDisplayUseCase, playEnhanceEffectUseCase);
        _synergyBinder.Initialize(
            getSynergyStatusUseCase, getRelicSummaryUseCase, getSynergyInfoUseCase, getRelicInfoUseCase,
            getEnhanceDisplayUseCase, playEnhanceEffectUseCase, _relicBarBinder);
        _buffBarView.Initialize(buffUseCase, getBuffInfoUseCase.GetName, getBuffInfoUseCase.GetEffect);
        _buffEffectBinder.Initialize(
            buffUseCase, requestStatusManager, playEnhanceEffectUseCase, playEquipmentEffectUseCase,
            getActiveEquipmentDisplayUseCase);
        _recoveryBinder.Initialize(
            getRecoveryUseCase, abandonRunUseCase, requestStatusManager, getRelicInfoUseCase, showCurrencyChangesUseCase);
        _gameOverBinder.Initialize(playGameOverUseCase, requestStatusManager);
        _enhanceInputView.Initialize(enhanceUseCase);
        _hammerView.Initialize(playEnhanceEffectUseCase);
        _enhanceResultEffectView.Initialize(playEnhanceEffectUseCase);
        _specialEnhanceEffectView.Initialize(playEnhanceEffectUseCase);
        _enhanceInfoView.Initialize(getEnhanceDisplayUseCase);
        _probabilityDetailPopup.Initialize(getEnhanceDisplayUseCase);
        _targetLevelPanel.Initialize(setEnhanceTargetUseCase, getEnhanceDisplayUseCase);
        _finalEnhancePanel.Initialize(finalEnhanceUseCase, getEnhanceDisplayUseCase);
        if (hasResultScreens)
        {
            _runResultBinder.Initialize(
                getRunResultUseCase, new ChooseRunResultUseCase(runResultChoiceManager), getRelicInfoUseCase,
                getSynergyInfoUseCase, runVersion, requestStatusManager);
            _endingBinder.Initialize(
                getRunResultUseCase, new AdvanceEndingUseCase(endingProgressManager), requestStatusManager);
            _runResultBinder.ReturnedToTitle += _titleBinder.Open;
        }

        _titleBinder.Initialize(
            checkRunUseCase, new StartRunUseCase(runManager), new ContinueRunUseCase(runManager), leaveRunUseCase,
            watchRunUseCase, _endingBinder);
        _playTimeBinder.Initialize(new TrackPlayTimeUseCase(playTimeManager));
        _analyticsBinder.Initialize(new AnalyticsConsentUseCase(analyticsConsentManager), _accountView);
        _analyticsFlushBinder.Initialize(new FlushAnalyticsUseCase(analyticsEventManager), leaveRunUseCase);
        _analyticsInputBinder.Initialize(
            new RecordEnhanceInputUseCase(analyticsEventManager, runManager, enhanceManager, getNowMs),
            new RecordShortcutUseCase(analyticsEventManager, runManager, requestStatusManager, sellManager),
            recordFinalChargeUseCase, _finalEnhancePanel);
        _analyticsScreenBinder.Initialize(
            new RecordScreenUseCase(analyticsEventManager, analyticsConsentManager, getNowMs),
            _relicBarView, _sellConfirmPopup, _probabilityDetailPopup, _targetLevelPanel);
    }
}
