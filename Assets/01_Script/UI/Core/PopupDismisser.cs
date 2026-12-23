using UnityEngine;

// ESC로 열려 있는 창을 한 번에 하나씩 닫는다. 닫은 창이 있으면 true를 돌려준다.
public class PopupDismisser
{
    private readonly SellConfirmPopup _sellConfirmPopup;
    private readonly ProbabilityDetailPopup _probabilityDetailPopup;
    private readonly TargetLevelPanel _targetLevelPanel;

    public PopupDismisser(
        SellConfirmPopup sellConfirmPopup, ProbabilityDetailPopup probabilityDetailPopup, TargetLevelPanel targetLevelPanel)
    {
        _sellConfirmPopup = sellConfirmPopup;
        _probabilityDetailPopup = probabilityDetailPopup;
        _targetLevelPanel = targetLevelPanel;
    }

    // 판매 확인창은 꺼지면 스스로 취소로 끝낸다.
    public bool DismissConfirmation()
    {
        return Hide(_sellConfirmPopup);
    }

    public bool DismissDetail()
    {
        return Hide(_probabilityDetailPopup) || Hide(_targetLevelPanel);
    }

    private static bool Hide(Component popup)
    {
        if (!popup.gameObject.activeInHierarchy)
        {
            return false;
        }

        popup.gameObject.SetActive(false);
        return true;
    }
}
