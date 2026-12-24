using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Supabase;
using UnityEngine;
using UnityEngine.UI;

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
    [SerializeField] private RunOpeningView _runOpeningView;
    [SerializeField] private PlayTimeBinder _playTimeBinder;
    [SerializeField] private AnalyticsBinder _analyticsBinder;
    [SerializeField] private Button _analyticsSettings;
    [SerializeField] private AnalyticsFlushBinder _analyticsFlushBinder;

    [SerializeField] private AnalyticsInputBinder _analyticsInputBinder;
    [SerializeField] private AnalyticsScreenBinder _analyticsScreenBinder;

    // 아래 화면은 프리팹을 배치하기 전에는 비어 있다. 결과나 엔딩이 비어 있으면 회차가 끝난 뒤 타이틀로 나간다.
    [SerializeField] private RunResultBinder _runResultBinder;
    [SerializeField] private RunResultView _runResultView;
    [SerializeField] private EndingBinder _endingBinder;
    [SerializeField] private EndingView _endingView;
    [SerializeField] private TutorialBinder _tutorialBinder;
    [SerializeField] private TutorialView _tutorialView;
    [SerializeField] private Button _sellHelp;
    [SerializeField] private Button _storageHelp;
    [SerializeField] private Button _shopHelp;
    [SerializeField] private Button _relicHelp;
    [SerializeField] private Button _buffHelp;
    [SerializeField] private Button _codexHelp;
    [SerializeField] private AnalyticsTutorialBinder _analyticsTutorialBinder;
    [SerializeField] private PauseRunBinder _pauseRunBinder;
    [SerializeField] private ForgeMusicBinder _forgeMusicBinder;
    [SerializeField] private ShopBinder _shopBinder;
    [SerializeField] private StorageBinder _storageBinder;
    [SerializeField] private StorageSlotBarView _storageSlotBarView;
    [SerializeField] private CodexBinder _codexBinder;
    [SerializeField] private CodexView _codexView;
    [SerializeField] private FinalChallengeBinder _finalChallengeBinder;
    [SerializeField] private FinalImpactView _finalImpactView;
    [SerializeField] private SaveScreenView _saveScreenView;
    [SerializeField] private CanvasGroup _saveBackground;
    [SerializeField] private GameFeelView _gameFeelView;

    // 보관함의 끌기 영역. 장비는 클릭하면 강화하고 모루에는 놓을 수만 있다.
    [SerializeField] private EquipmentDragView _equipmentDragView;
    [SerializeField] private EquipmentClickView _equipmentClickView;
    [SerializeField] private Graphic _anvilDropArea;

    // 전체 화면을 덮는 프리팹에서 안내가 강조할 부분
    [SerializeField] private RectTransform _relicTarget;
    [SerializeField] private RectTransform _shopTarget;
    [SerializeField] private RectTransform _storageTarget;
    [SerializeField] private RectTransform _targetButton;
    [SerializeField] private RectTransform _codexTarget;

    [SerializeField] private ContentIcons _contentIcons;

    [SerializeField] private AudioToggleView _titleAudioToggles;
    [SerializeField] private AudioToggleView _pauseAudioToggles;

    private WatchAudioDuckUseCase _audioDuck;
    private Action _unbindAnalyticsLabel;
    private RelicEffectView[] _relicEffects;
    private SynergyActivationEffectView _synergyEffect;

    private void BindAudioDuck(PlayEnhanceEffectUseCase effects)
    {
        _audioDuck = new WatchAudioDuckUseCase(effects);
        _audioDuck.Requested += _forgeMusicBinder.Duck;
        _relicEffects = _relicBarView.GetComponentsInChildren<RelicEffectView>(true);
        foreach (var effect in _relicEffects)
        {
            effect.DuckRequested += _forgeMusicBinder.Duck;
        }
        _synergyEffect = _relicBarView.GetComponentInChildren<SynergyActivationEffectView>(true);
        _synergyEffect.DuckRequested += _forgeMusicBinder.Duck;
    }

    private void InitializeAudio()
    {
        var preferences = new AudioPreferenceUseCase(new AudioPreferenceManager(new AudioPreferenceRepository()));
        gameObject.AddComponent<AudioChannelView>().Initialize(preferences);
        _titleAudioToggles.Initialize(preferences);
        _pauseAudioToggles.Initialize(preferences);
        if (_pauseRunBinder != null && _forgeMusicBinder != null)
        {
            _pauseRunBinder.PausedChanged += _forgeMusicBinder.SetPaused;
        }
    }

    private void OnDestroy()
    {
        _unbindAnalyticsLabel?.Invoke();
        if (_analyticsBinder != null && _titleBinder != null)
        {
            _analyticsBinder.VisibilityChanged -= _titleBinder.SetConsentOpen;
        }
        if (_audioDuck != null)
        {
            _audioDuck.Requested -= _forgeMusicBinder.Duck;
            _audioDuck.Dispose();
            foreach (var effect in _relicEffects)
            {
                effect.DuckRequested -= _forgeMusicBinder.Duck;
            }
            if (_synergyEffect != null)
            {
                _synergyEffect.DuckRequested -= _forgeMusicBinder.Duck;
            }
        }
        if (_pauseRunBinder != null && _forgeMusicBinder != null)
        {
            _pauseRunBinder.PausedChanged -= _forgeMusicBinder.SetPaused;
        }
    }

    private void Awake()
    {
        InitializeAudio();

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
        // 회차가 바뀌어도 유지하되 다른 로그인에 시청 이력을 넘기지 않는다.
        _accountView.SignedIn += () => buffManager.Presentation.BeginAccount();
        _accountView.SignedOut += buffManager.Presentation.EndAccount;
        var playStateRepository = new PlayStateRepository(gameRequestManager);
        // 도감이 회차 시간을 멈추지만 시간 관리자는 회차 상태가 있어야 만들 수 있어 나중에 넣는다.
        PlayTimeManager playTimeManager = null;
        var codexManager = new CodexManager(
            masterDataManager, CodexRepository.FromPlayState(playStateRepository), buffManager, requestStatusManager,
            () => playTimeManager.PauseClock(), relicManager);
        var shopManager = new ShopManager(
            new ShopRepository(gameRequestManager), masterDataManager, requestStatusManager,
            currencyManager, relicManager, synergyManager, buffManager, codexManager);
        var runStateManager = new RunStateManager(
            currencyManager, equipmentManager, relicManager, synergyManager, buffManager, shopManager, codexManager);
        var sellManager = new SellManager(
            new SellRepository(gameRequestManager), masterDataManager, requestStatusManager, currencyManager,
            equipmentManager, relicManager, buffManager, shopManager, runStateManager);
        var enhanceManager = new EnhanceManager(
            new EnhanceRepository(gameRequestManager), masterDataManager, gameRequestManager, requestStatusManager,
            currencyManager, equipmentManager, buffManager, sellManager, runStateManager, getNowMs);
        var runManager = new RunManager(
            new RunRepository(gameRequestManager), runVersion, masterDataManager, gameRequestManager, requestStatusManager,
            buffManager, enhanceManager, runStateManager);
        // 화면이 없어도 조건을 모아 저장하고, 화면을 배치하면 미뤄 둔 안내부터 보여 준다.
        var tutorialManager = new TutorialManager(buffManager, masterDataManager);
        runStateManager.Restored += tutorialManager.Restore;
        runManager.Left += tutorialManager.Leave;
        playTimeManager = new PlayTimeManager(
            playStateRepository, runManager, buffManager, requestStatusManager,
            new PausableClock(getNowMs), tutorialManager, shopManager);
        // 타이틀로 나가면 회차가 없어 저장할 수 없으므로 책을 덮을 때 읽은 항목을 보낸다.
        codexManager.OpenChanged += isOpen =>
        {
            if (!isOpen)
            {
                codexManager.FlushAsync().Forget();
            }
        };
        var storageManager = new StorageManager(
            new StorageRepository(gameRequestManager), masterDataManager, equipmentManager, buffManager, sellManager,
            shopManager, currencyManager, relicManager, synergyManager, requestStatusManager);
        // 이전 회차나 이전 계정의 늦은 응답이 지금 상태를 덮지 않게 한다.
        Func<(string SessionId, string RunId)> requestContext = () => (authManager.Player?.SessionId, runVersion.RunId);
        relicManager.RequestContext = requestContext;
        codexManager.RequestContext = requestContext;
        shopManager.RequestContext = requestContext;
        shopManager.CurrentSaveVersion = () => runVersion.SaveVersion;
        storageManager.RequestContext = requestContext;
        var gameFlowManager = new GameFlowManager(
            new GameFlowRepository(gameRequestManager), gameRequestManager, runManager, runStateManager, requestStatusManager,
            playTimeManager);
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
        var openShopUseCase = new OpenShopUseCase(shopManager, showCurrencyChangesUseCase);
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
        var tutorialUseCase = new TutorialUseCase(tutorialManager, requestStatusManager);
        new WatchTutorialUseCase(tutorialUseCase, playEnhanceEffectUseCase, playSaleEffectUseCase);
        var watchRunContextUseCase = new WatchRunContextUseCase(runManager, runStateManager, enhanceManager);
        var setEnhanceTargetUseCase = new SetEnhanceTargetUseCase(enhanceManager);
        var getEnhanceDisplayUseCase = new GetEnhanceDisplayUseCase(enhanceManager);
        var getForgeStageUseCase = new GetForgeStageUseCase(runStateManager, masterDataManager);
        var leaveRunUseCase = new LeaveRunUseCase(runManager);
        var getRecoveryUseCase = new GetRecoveryUseCase(gameFlowManager);
        var abandonRunUseCase = new AbandonRunUseCase(gameFlowManager, playTimeManager);
        var playGameOverUseCase = new PlayGameOverUseCase(gameFlowManager, runStateManager);
        var getRunResultUseCase = new GetRunResultUseCase(runResultManager);
        var checkRunUseCase = new CheckRunUseCase(runManager, hasResultScreens ? runResultChoiceManager : null);
        var watchRunUseCase = new WatchRunUseCase(runManager, runResultManager, authManager, gameRequestManager);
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
        // Tab 직후에는 StorageInputBinder.Update가 아직 입력을 잠그지 않았다.
        bool StorageBlocksGameplay() => _storageBinder != null && _storageBinder.BlocksGameplay;
        bool HasEnhancePopup() => _probabilityDetailPopup.gameObject.activeInHierarchy ||
            _targetLevelPanel.gameObject.activeInHierarchy;
        _relicBarView.IsManagementBlocked = () => shopManager.State != ShopState.Closed || StorageBlocksGameplay() || HasEnhancePopup();
        _relicBarView.PopupChanged += new HoldBuffTimerUseCase(buffManager).Set;
        _relicBarView.Initialize(
            requestStatusManager, moveRelicUseCase, getRelicMovePreviewUseCase, getRelicSummaryUseCase,
            _relicBarBinder.OpenAction, getRelicInfoUseCase.GetRelic, getRelicInfoUseCase.GetGrade,
            getRelicInfoUseCase.GetActiveSynergies);
        var inputGate = new InputGate();
        _relicBarBinder.Initialize(
            getSalePreviewUseCase, getShopViewUseCase, getEnhanceDisplayUseCase, playEnhanceEffectUseCase, inputGate);
        _synergyBinder.Initialize(
            getSynergyStatusUseCase, getRelicSummaryUseCase, getSynergyInfoUseCase, getRelicInfoUseCase,
            getEnhanceDisplayUseCase, playEnhanceEffectUseCase, _relicBarBinder);
        _buffBarView.Initialize(buffUseCase, getBuffInfoUseCase.GetName, getBuffInfoUseCase.GetEffect);
        _buffEffectBinder.Initialize(
            buffUseCase, requestStatusManager, playEnhanceEffectUseCase, playEquipmentEffectUseCase,
            getActiveEquipmentDisplayUseCase, _finalImpactView, leaveRunUseCase);
        if (_finalImpactView != null)
        {
            _finalImpactView.Initialize(
                playEnhanceEffectUseCase, leaveRunUseCase, requestStatusManager, buffUseCase);
            playEnhanceEffectUseCase.WaitForFinalStrikeAsync = _finalImpactView.WaitForStrikeAsync;
        }

        if (_gameFeelView != null)
        {
            var gameFeelUseCase = new GameFeelUseCase(new GameFeelManager());
            new WatchGameFeelUseCase(gameFeelUseCase, playEnhanceEffectUseCase, runManager, runStateManager);
            _gameFeelView.Initialize(gameFeelUseCase);
        }

        _recoveryBinder.Initialize(
            getRecoveryUseCase, abandonRunUseCase, requestStatusManager, getRelicInfoUseCase, showCurrencyChangesUseCase);
        _gameOverBinder.Initialize(playGameOverUseCase, requestStatusManager);
        _enhanceInputView.Initialize(enhanceUseCase);
        _hammerView.Initialize(playEnhanceEffectUseCase);
        _enhanceResultEffectView.Initialize(playEnhanceEffectUseCase);
        if (_endingView != null)
        {
            // 엔딩에서 이번 회차의 첫 타격음을 다시 들려준다.
            var endingBirthView = _endingView.GetComponentInChildren<EndingBirthView>(true);
            _enhanceResultEffectView.StrikePlayed += (clip, pitch) =>
                endingBirthView.RememberFirstStrike(runVersion.RunId, clip, pitch);
        }

        _specialEnhanceEffectView.Initialize(playEnhanceEffectUseCase);
        _enhanceInfoView.Initialize(getEnhanceDisplayUseCase);
        _probabilityDetailPopup.Initialize(getEnhanceDisplayUseCase);
        _targetLevelPanel.Initialize(setEnhanceTargetUseCase, getEnhanceDisplayUseCase);
        _finalEnhancePanel.Initialize(finalEnhanceUseCase, getEnhanceDisplayUseCase);
        if (_forgeMusicBinder != null)
        {
            _forgeMusicBinder.Initialize(getForgeStageUseCase, leaveRunUseCase);
            BindAudioDuck(playEnhanceEffectUseCase);
            _forgeMusicBinder.gameObject.AddComponent<ForgeCueBinder>().Initialize(
                new WatchForgeCueUseCase(playEnhanceEffectUseCase, equipmentManager));
        }

        if (_finalChallengeBinder != null)
        {
            var watchFinalChallengeUseCase = new WatchFinalChallengeUseCase(authManager);
            _finalChallengeBinder.Initialize(
                getEnhanceDisplayUseCase, leaveRunUseCase, recordFinalChargeUseCase,
                watchFinalChallengeUseCase.HasSeen, watchFinalChallengeUseCase.MarkSeen);
        }

        // 강화, 상점과 엔딩이 같은 도감 연출을 쓴다. 도감 화면이 없으면 연출만 건너뛴다.
        Func<CodexPresentation, UniTask> showCodex = _ => UniTask.CompletedTask;
        if (_codexBinder != null)
        {
            showCodex = _codexBinder.ShowAsync;
        }

        var playCodexEventsUseCase = new PlayCodexEventsUseCase(codexManager, showCodex);

        if (hasResultScreens)
        {
            _runResultBinder.Initialize(
                getRunResultUseCase, new ChooseRunResultUseCase(runResultChoiceManager), getRelicInfoUseCase,
                getSynergyInfoUseCase, runVersion, requestStatusManager);
            _endingBinder.Initialize(
                getRunResultUseCase, new AdvanceEndingUseCase(endingProgressManager), requestStatusManager,
                playCodexEventsUseCase.AfterDetailAsync);
            _runResultBinder.ReturnedToTitle += _titleBinder.Open;
        }

        // 재도전은 결과 화면에서 같은 연출을 시작한다. 이어하기와 재조회에는 장비를 다시 지급하지 않는다.
        IDisposable openingPause = null;
        void ResumeTimer()
        {
            openingPause?.Dispose();
            openingPause = null;
        }
        _runOpeningView.Started += () => openingPause ??= buffUseCase.PauseTimer();
        _runOpeningView.EquipmentRequested += () =>
            playEquipmentEffectUseCase.ExecuteAsync(EquipmentEffect.NewEquipment).Forget();
        _runOpeningView.Finished += ResumeTimer;
        _runOpeningView.Cancelled += ResumeTimer;
        runManager.Left += _runOpeningView.Cancel;
        runManager.Left += () => _relicBarView.TryDismissManagement();
        _titleBinder.NewRunStarted += () => _runOpeningView.Play(requestStatusManager, false);
        _titleBinder.Initialize(
            checkRunUseCase, new StartRunUseCase(runManager), new ContinueRunUseCase(runManager), leaveRunUseCase,
            watchRunUseCase, _endingBinder);
        if (_saveScreenView != null)
        {
            var saveScreenManager = new SaveScreenManager(
                new SaveResetRepository(gameRequestManager.EnterAsync<SaveResetDto>), requestStatusManager, runManager.Saved,
                () => authManager.Player?.SessionId, () => _titleBinder.IsMenuReady, () => Time.realtimeSinceStartupAsDouble);
            var saveScreenUseCase = new SaveScreenUseCase(saveScreenManager);
            runManager.ConfirmRecovery = async response =>
                await saveScreenManager.HandleAsync(response, response.Result?.SaveRecovered == true) == SaveRecoveryDecision.Normal;
            // 초기화하면 서버가 세션을 끝내므로 다시 로그인하게 한다.
            saveScreenManager.RequireLogin += () => _accountView.SignOut(string.Empty);
            _accountView.SignedOut += saveScreenUseCase.Disconnect;
            // 저장 안내 뒤의 메뉴가 키보드로 실행되지 않게 한다.
            saveScreenUseCase.Changed += () => _saveBackground.interactable = saveScreenUseCase.State == SaveScreenState.Closed;
            _saveScreenView.Initialize(saveScreenUseCase);
        }

        if (_codexBinder != null)
        {
            _codexBinder.Initialize(
                new OpenCodexUseCase(codexManager), new EnterCodexCategoryUseCase(codexManager),
                new GetCodexViewUseCase(codexManager), new NavigateCodexLinkUseCase(codexManager), tutorialUseCase,
                _contentIcons.GetContent);
            new WatchCodexUseCase(
                playCodexEventsUseCase, requestStatusManager, playEnhanceEffectUseCase, runManager);
            watchRunContextUseCase.Changed += (highestLevel, _) => _codexBinder.UpdateHighestLevel(highestLevel);
        }

        if (_shopBinder != null)
        {
            _shopBinder.Initialize(
                openShopUseCase, getShopViewUseCase, refreshShopUseCase, purchaseRelicUseCase, toggleShopLockUseCase,
                leaveRunUseCase, checkLastChanceUseCase, playCodexEventsUseCase,
                tutorialUseCase, _contentIcons.GetRelic, getRelicInfoUseCase.GetGrade, openShopUseCase.MarkSeen,
                _relicBarView.AcquireAsync, _synergyBinder.CompleteAsync);
            watchRunContextUseCase.Changed += _shopBinder.UpdateContext;
        }

        if (_storageBinder != null)
        {
            _storageBinder.IsOtherPopupOpen = () => _relicBarView.IsOpen || HasEnhancePopup();
            _storageBinder.Initialize(
                new ResolveStorageInputUseCase(storageManager), new StoreEquipmentUseCase(storageManager, playEquipmentEffectUseCase),
                new SwapEquipmentUseCase(storageManager, playEquipmentEffectUseCase), new MoveStorageSlotUseCase(storageManager),
                new SellAndStoreUseCase(storageManager, playSaleEffectUseCase, playEquipmentEffectUseCase),
                sellStoredEquipmentUseCase, bulkSellUseCase,
                tutorialUseCase, _contentIcons.GetEquipment, () => watchRunContextUseCase.Combo);
            playEnhanceEffectUseCase.ResultRequested += plan =>
                _storageBinder.PlayAutoStoredAsync(plan.Result.AutoAction).Forget();
            sellActiveEquipmentUseCase.IsStorageBlocked = StorageBlocksGameplay;
            gameObject.AddComponent<StorageInputBinder>().Initialize(
                _storageBinder, inputGate, _anvilDropArea, _enhanceInputView, _sellInputView, _relicBarView);
            _equipmentDragView.Initialize(getActiveEquipmentDisplayUseCase, _contentIcons.GetEquipment);
        }

        // 계속하기 화면이 없으면 탭을 떠났다가 돌아올 수 없으므로 화면이 있을 때만 일시정지를 쓴다.
        PauseRunManager pauseRunManager = null;
        if (_pauseRunBinder != null)
        {
            HoldButtonView holdButton = _finalEnhancePanel.GetComponentInChildren<HoldButtonView>(true);
            var holdCancelBinder = holdButton.gameObject.AddComponent<HoldCancelBinder>();
            holdCancelBinder.Initialize(holdButton, () =>
            {
                if (_finalChallengeBinder != null)
                {
                    _finalChallengeBinder.CancelHold();
                    return;
                }

                holdButton.CancelHold();
                recordFinalChargeUseCase.Cancel();
            });
            // 포인터가 움직이지 않아도 창을 열면 기존 도전 입력은 끝난다.
            void CancelOnOpen() => holdCancelBinder.Cancel();
            _relicBarView.PopupChanged += open =>
            {
                if (open)
                {
                    CancelOnOpen();
                }
            };
            _storageSlotBarView.Opened += CancelOnOpen;
            _codexView.Opened += CancelOnOpen;
            _tutorialView.HelpOpened += CancelOnOpen;
            shopManager.StateChanged += state =>
            {
                if (state != ShopState.Closed)
                {
                    CancelOnOpen();
                }
            };
            sellManager.StateChanged += state =>
            {
                if (state == SaleState.AwaitingConfirmation)
                {
                    CancelOnOpen();
                }
            };
            pauseRunManager = new PauseRunManager(
                runManager, requestStatusManager, playTimeManager, holdCancelBinder.Cancel);
            var popupDismisser = new PopupDismisser(_sellConfirmPopup, _probabilityDetailPopup, _targetLevelPanel);
            _pauseRunBinder.Initialize(new PauseRunUseCase(
                pauseRunManager,
                () => _recoveryBinder.DismissConfirmation() || popupDismisser.DismissConfirmation(),
                () => (_tutorialBinder != null && _tutorialBinder.TryDismissHelp()) ||
                    _pauseRunBinder.TryDismissMenu(),
                () => _relicBarView.TryDismissManagement() || popupDismisser.DismissDetail()));
            new RecordPauseUseCase(
                analyticsEventManager, analyticsConsentManager, runManager, pauseRunManager, getNowMs);
        }

        _playTimeBinder.Initialize(new TrackPlayTimeUseCase(playTimeManager, pauseRunManager));
        if (_tutorialBinder != null)
        {
            var tutorialInputBinder = gameObject.AddComponent<TutorialInputBinder>();
            Behaviour[] blockedInputs = { _sellInputView, _relicBarView, _storageSlotBarView, _codexView };
            tutorialInputBinder.Initialize(
                tutorialUseCase, enhanceUseCase, inputGate, blockedInputs.Where(input => input != null).ToArray());
            var tutorialTargets = new TutorialTargets(new Dictionary<string, Component>
            {
                [TutorialView.PauseTarget] = _pauseRunBinder == null ? null : _pauseRunBinder.PauseButton,
                ["T01"] = _enhanceInfoView,
                ["T02"] = _sellInputView,
                ["T03"] = _codexTarget,
                ["T04"] = _sellInputView,
                ["T05"] = _storageTarget,
                ["T06"] = _targetButton,
                ["T07"] = _shopTarget,
                ["T08"] = _relicTarget,
                ["T09"] = _relicTarget,
                ["T10"] = _relicTarget,
                ["T11"] = _enhanceInfoView,
                ["T12"] = _buffBarView,
                ["T13"] = _codexTarget,
                ["T14"] = _finalEnhancePanel
            });
            _tutorialBinder.Initialize(
                tutorialUseCase, leaveRunUseCase, requestStatusManager, tutorialTargets.Find,
                () => getEnhanceDisplayUseCase.Execute() is { FinalEquipmentId: not null, Breakdown: { } breakdown }
                    ? EnhanceText.GetProbabilities(breakdown.Final, true)
                    : "",
                tutorialInputBinder.Strike);
            _sellHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T02"));
            _storageHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T05"));
            _shopHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T07"));
            _relicHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T08"));
            _buffHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T12"));
            _codexHelp.onClick.AddListener(() => _tutorialView.ShowHelp("T13"));
            _analyticsTutorialBinder.Initialize(
                new RecordTutorialUseCase(analyticsEventManager, analyticsConsentManager, getNowMs),
                tutorialUseCase, _tutorialView, leaveRunUseCase);
        }

        _titleBinder.BindAnalyticsSettings(_analyticsSettings);
        var settingsLabel = _analyticsSettings.GetComponentInChildren<TMPro.TMP_Text>(true);
        void RefreshSettingsLabel()
        {
            settingsLabel.text = AnalyticsText.GetSettingsLabel(analyticsConsentManager.Status);
        }
        analyticsConsentManager.Changed += RefreshSettingsLabel;
        _unbindAnalyticsLabel = () => analyticsConsentManager.Changed -= RefreshSettingsLabel;
        RefreshSettingsLabel();
        _analyticsBinder.VisibilityChanged += _titleBinder.SetConsentOpen;
        _analyticsBinder.Initialize(new AnalyticsConsentUseCase(analyticsConsentManager), _accountView);
        _analyticsFlushBinder.Initialize(new FlushAnalyticsUseCase(analyticsEventManager), leaveRunUseCase);
        _analyticsFlushBinder.gameObject.AddComponent<AnalyticsErrorBinder>().Initialize(new RecordErrorUseCase(
            analyticsEventManager, analyticsConsentManager, runManager, equipmentManager, requestStatusManager, getNowMs));
        var recordEnhanceInputUseCase = new RecordEnhanceInputUseCase(
            analyticsEventManager, runManager, enhanceManager, getNowMs);
        _analyticsInputBinder.Initialize(
            recordEnhanceInputUseCase,
            new RecordShortcutUseCase(analyticsEventManager, runManager, requestStatusManager, sellManager,
                tutorialManager, () => _relicBarView.CanToggleManagement),
            recordFinalChargeUseCase, _finalEnhancePanel);
        if (_equipmentClickView != null)
        {
            _equipmentClickView.Initialize(
                enhanceUseCase, recordEnhanceInputUseCase, () => enhanceManager.Judge(false) != EnhanceBlock.Unavailable);
        }

        _analyticsScreenBinder.Initialize(
            new RecordScreenUseCase(analyticsEventManager, analyticsConsentManager, getNowMs),
            _relicBarView, _sellConfirmPopup, _probabilityDetailPopup, _targetLevelPanel);
        _analyticsScreenBinder.AddContent(
            new RecordContentUseCase(
                analyticsEventManager, analyticsConsentManager, runManager, shopManager, currencyManager, codexManager, getNowMs),
            _storageSlotBarView, _codexView);
        if (hasResultScreens)
        {
            _analyticsScreenBinder.AddEnding(_endingView, _runResultView, getRunResultUseCase);
        }
    }
}
