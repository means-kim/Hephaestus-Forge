using System;
using System.Collections.Generic;
using UnityEngine;

// 게임 화면의 창이 열리고 닫힌 것을 분석에 알린다. 창마다 여는 방법이 달라 프레임마다 상태를 본다.
public class AnalyticsScreenBinder : MonoBehaviour
{
    private readonly List<Screen> _screens = new();
    private RecordScreenUseCase _recordScreenUseCase;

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

    private void Update()
    {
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
