using System;
using UnityEngine;

public class PauseRunBinder : MonoBehaviour
{
    [SerializeField] private PauseRunView _view;
    [SerializeField] private ShopBinder _shop;
    [SerializeField] private StorageBinder _storage;
    [SerializeField] private CodexBinder _codex;
    private PauseRunUseCase _actions;

    public void Initialize(PauseRunUseCase actions)
    {
        if (_actions != null)
        {
            throw new InvalidOperationException("이미 연결된 일시정지 화면입니다.");
        }
        _view.Initialize(actions);
        _actions = actions;
        _actions.CancelPendingInput += CancelPendingInput;
    }

    private void CancelPendingInput()
    {
        if (_storage != null)
        {
            _storage.CancelPendingInput();
        }
        if (_shop != null)
        {
            _shop.CancelPendingInput();
        }
    }

    private void OnDestroy()
    {
        if (_actions != null)
        {
            _actions.CancelPendingInput -= CancelPendingInput;
        }
    }

    public void PlaySettingsOpened()
    {
        if (_view != null)
        {
            _view.PlaySettingsOpened();
        }
    }

    // PauseRunUseCase의 마지막 콜백으로 넘긴다. 확인창과 상세창이 먼저 처리된다.
    public bool TryDismissMenu() => _shop.TryDismiss() || _storage.TryDismiss() || _codex.TryDismiss();
}
