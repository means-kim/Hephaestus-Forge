using System;
using System.Collections.Generic;
using UnityEngine;

// 게임 화면의 창이 열리고 닫힌 것을 분석에 알린다. 알림이 없는 창은 프레임마다 상태를 본다.
public class AnalyticsScreenBinder : MonoBehaviour
{
    private readonly List<Screen> _screens = new();
    private RecordScreenUseCase _recordScreenUseCase;
    private RelicBarView _relicBarView;
    private EndingView _endingView;
    private EndingSequence.Phase _endingPhase = EndingSequence.Phase.Done;
    private RecordContentUseCase _recordContentUseCase;
    private StorageSlotBarView _storageBarView;
    private CodexView _codexView;
    private bool _isStorageOpen;

    public void Initialize(
        RecordScreenUseCase recordScreenUseCase, RelicBarView relicBarView, SellConfirmPopup sellConfirmPopup,
        ProbabilityDetailPopup probabilityDetailPopup, TargetLevelPanel targetLevelPanel)
    {
        _recordScreenUseCase = recordScreenUseCase;
        _recordScreenUseCase.CollectionStarted += RememberVisibleScreens;
        // 닫기와 단축키로 다시 열기가 한 프레임에 겹쳐도 두 방문을 구분한다.
        _relicBarView = relicBarView;
        _relicBarView.PopupChanged += OnRelicPopupChanged;
        if (!sellConfirmPopup.TryGetComponent(out AnalyticsSaleRecorder recorder))
        {
            recorder = sellConfirmPopup.gameObject.AddComponent<AnalyticsSaleRecorder>();
        }
        recorder.Initialize(recordScreenUseCase);
        Add("probability_detail", () => probabilityDetailPopup.gameObject.activeInHierarchy);
        Add("target_level", () => targetLevelPanel.gameObject.activeInHierarchy);
    }

    // 엔딩의 각 장면과 회차 결과도 창으로 센다. Initialize 다음에 부른다.
    public void AddEnding(
        EndingView endingView, RunResultView runResultView, GetRunResultUseCase getRunResultUseCase)
    {
        _endingView = endingView;
        _endingView.Entered += SetEndingPhase;
        _endingView.Finished += FinishEnding;
        Add("ending_birth", () => _endingPhase == EndingSequence.Phase.Birth);
        Add("ending_detail", () => _endingPhase == EndingSequence.Phase.Detail);
        Add("ending_codex", () => _endingPhase == EndingSequence.Phase.Codex);
        Add("ending_story", () => _endingPhase == EndingSequence.Phase.Story);
        Add("ending_credits", () => _endingPhase == EndingSequence.Phase.Credits);
        // RunResultView가 결과를 띄우는 조건과 같다.
        Add("run_result", () => runResultView.isActiveAndEnabled && getRunResultUseCase.Execute()?.CanChoose == true);
    }

    // 상점, 보관함, 도감의 체류와 고른 도감 카드를 남긴다. 화면이 없으면 null을 넘긴다.
    public void AddContent(
        RecordContentUseCase recordContentUseCase, StorageSlotBarView storageBarView, CodexView codexView = null)
    {
        _recordContentUseCase = recordContentUseCase;
        _storageBarView = storageBarView;
        if (_storageBarView != null)
        {
            _storageBarView.Opened += OpenStorage;
        }

        _codexView = codexView;
        if (_codexView != null)
        {
            _codexView.ContentSelected += _recordContentUseCase.ViewCodexContent;
        }
    }

    private void Update()
    {
        UpdateContent();
        // 결과를 복원하며 Stop을 호출하면 화면이 활성 상태여도 Finished가 오지 않는다.
        if (_endingView != null && (!_endingView.isActiveAndEnabled || !_endingView.IsPlaying))
        {
            FinishEnding();
        }

        foreach (Screen screen in _screens)
        {
            bool isOpen = screen.GetIsOpen();
            if (isOpen == screen.IsOpen)
            {
                continue;
            }

            screen.IsOpen = isOpen;
            Notify(screen.Id, isOpen);
        }
    }

    private void OnDestroy()
    {
        if (_recordScreenUseCase != null)
        {
            _recordScreenUseCase.CollectionStarted -= RememberVisibleScreens;
        }

        if (_relicBarView != null)
        {
            _relicBarView.PopupChanged -= OnRelicPopupChanged;
        }

        if (_storageBarView != null)
        {
            _storageBarView.Opened -= OpenStorage;
        }

        if (_codexView != null)
        {
            _codexView.ContentSelected -= _recordContentUseCase.ViewCodexContent;
        }

        if (_endingView != null)
        {
            _endingView.Entered -= SetEndingPhase;
            _endingView.Finished -= FinishEnding;
        }
    }

    // 직전 프레임과 참여 응답 사이에 열린 창도 참여 전부터 열려 있던 창이다.
    private void RememberVisibleScreens()
    {
        foreach (Screen screen in _screens)
        {
            screen.IsOpen = screen.GetIsOpen();
        }
    }

    private void OnRelicPopupChanged(bool isOpen)
    {
        Notify("relic_manage", isOpen);
    }

    private void OpenStorage()
    {
        _isStorageOpen = true;
        _recordContentUseCase.OpenStorage();
    }

    // 보관함은 열릴 때만 알린다. 드래그와 바로 보관도 조작을 막으므로 연 뒤에만 막힘이 풀린 것을 닫힘으로 본다.
    private void UpdateContent()
    {
        _isStorageOpen = _isStorageOpen && _storageBarView != null;
        if (_isStorageOpen)
        {
            _isStorageOpen = _storageBarView.BlocksGameplay;
        }

        _recordContentUseCase?.Update(_isStorageOpen);
    }

    private void SetEndingPhase(EndingSequence.Phase phase)
    {
        _endingPhase = phase;
    }

    private void FinishEnding()
    {
        _endingPhase = EndingSequence.Phase.Done;
    }

    private void Add(string id, Func<bool> getIsOpen)
    {
        _screens.Add(new Screen { Id = id, GetIsOpen = getIsOpen });
    }

    private void Notify(string id, bool isOpen)
    {
        if (isOpen)
        {
            _recordScreenUseCase.Open(id);
        }
        else
        {
            _recordScreenUseCase.Close(id);
        }
    }

    private class Screen
    {
        public string Id;
        public Func<bool> GetIsOpen;
        public bool IsOpen;
    }
}
