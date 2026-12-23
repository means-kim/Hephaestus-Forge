using System;
using UnityEngine;

public class PauseRunBinder : MonoBehaviour
{
    [SerializeField] private PauseRunView _view;
    [SerializeField] private ShopBinder _shop;
    [SerializeField] private StorageBinder _storage;
    [SerializeField] private CodexBinder _codex;
    private PauseRunUseCase _actions;

    public event Action<bool> PausedChanged;

    public RectTransform PauseButton => _view.PauseButton;

    public void Initialize(PauseRunUseCase actions)
    {
        if (_actions != null)
        {
            throw new InvalidOperationException("이미 연결된 일시정지 화면입니다.");
        }
        _view.Initialize(actions);
        _actions = actions;
        _actions.CancelPendingInput += CancelPendingInput;
        _actions.Changed += SyncPause;
    }

    private void SyncPause()
    {
        PausedChanged?.Invoke(_actions.State != PauseState.Playing);
        if (_codex != null)
        {
            _codex.SyncPause(_actions.State != PauseState.Playing, _actions.Available);
        }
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
            _actions.Changed -= SyncPause;
        }
    }

    public void PlaySettingsOpened()
    {
        if (_view != null)
        {
            _view.PlaySettingsOpened();
        }
    }

    // 도감은 상점·보관함 위에서도 열린다. 열람 잠금을 먼저 풀고 아래 메뉴는 다음 Esc까지 유지한다.
    public bool TryDismissMenu() => _codex.TryDismiss() || _shop.TryDismiss() || _storage.TryDismiss();
}
