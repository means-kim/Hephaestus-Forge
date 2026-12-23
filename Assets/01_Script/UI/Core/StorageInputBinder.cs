using UnityEngine;
using UnityEngine.UI;

// 보관함을 열거나 장비를 끄는 동안 강화, 판매, 유물 입력을 막는다. 모루는 그동안에만 놓을 자리로 켜서 평소의 강화 클릭을 막지 않는다.
public class StorageInputBinder : MonoBehaviour
{
    private StorageBinder _storageBinder;
    private InputGate _inputGate;
    private Graphic _anvil;
    private Behaviour[] _inputs;
    private bool _isBlocked;

    public void Initialize(StorageBinder storageBinder, InputGate inputGate, Graphic anvil, params Behaviour[] inputs)
    {
        _storageBinder = storageBinder;
        _inputGate = inputGate;
        _anvil = anvil;
        _inputs = inputs;
        _anvil.raycastTarget = false;
    }

    private void Update()
    {
        if (_storageBinder.BlocksGameplay != _isBlocked)
        {
            _isBlocked = !_isBlocked;
            _anvil.raycastTarget = _isBlocked;
            _inputGate.Set(this, _isBlocked, _inputs);
        }
    }
}
