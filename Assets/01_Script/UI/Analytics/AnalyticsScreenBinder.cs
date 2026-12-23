using System;
using System.Collections.Generic;
using UnityEngine;

// 게임 화면의 창이 열리고 닫힌 것을 분석에 알린다. 창마다 여는 방법이 달라 프레임마다 상태를 본다.
public class AnalyticsScreenBinder : MonoBehaviour
{
    private readonly List<Screen> _screens = new();
    private RecordScreenUseCase _recordScreenUseCase;
    private EndingView _endingView;
    private EndingSequence.Phase _endingPhase = EndingSequence.Phase.Done;

    public void Initialize(
        RecordScreenUseCase recordScreenUseCase, RelicBarView relicBarView, SellConfirmPopup sellConfirmPopup,
        ProbabilityDetailPopup probabilityDetailPopup, TargetLevelPanel targetLevelPanel)
    {
        _recordScreenUseCase = recordScreenUseCase;
        Add("relic_manage", () => relicBarView.IsOpen);
        Add("sell_confirm", () => sellConfirmPopup.gameObject.activeInHierarchy);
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

    private void Update()
    {
        // 엔딩 화면이 중간에 꺼지면 Finished가 오지 않는다.
        if (_endingView != null && !_endingView.isActiveAndEnabled)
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
            Notify(screen);
        }
    }

    private void OnDestroy()
    {
        if (_endingView != null)
        {
            _endingView.Entered -= SetEndingPhase;
            _endingView.Finished -= FinishEnding;
        }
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

    private void Notify(Screen screen)
    {
        if (screen.IsOpen)
        {
            _recordScreenUseCase.Open(screen.Id);
        }
        else
        {
            _recordScreenUseCase.Close(screen.Id);
        }
    }

    private class Screen
    {
        public string Id;
        public Func<bool> GetIsOpen;
        public bool IsOpen;
    }
}
