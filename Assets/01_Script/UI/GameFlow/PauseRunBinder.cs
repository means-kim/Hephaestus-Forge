using System;
using UnityEngine;

public class PauseRunBinder : MonoBehaviour
{
    [SerializeField] private PauseRunView _view;
    [SerializeField] private ShopBinder _shop;
    [SerializeField] private StorageBinder _storage;
    [SerializeField] private CodexBinder _codex;
    private bool _initialized;

    public void Initialize(PauseRunUseCase actions)
    {
        if (_initialized)
        {
            throw new InvalidOperationException("이미 연결된 일시정지 화면입니다.");
        }
        _initialized = true;
        _view.Initialize(actions);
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
