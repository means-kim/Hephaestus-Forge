using UnityEngine;

// 보관함을 열거나 장비를 끄는 동안 강화, 판매, 유물 입력을 막는다.
public class StorageInputBinder : MonoBehaviour
{
    private StorageBinder _storageBinder;
    private InputGate _inputGate;
    private Behaviour[] _inputs;
    private bool _isBlocked;

    public void Initialize(StorageBinder storageBinder, InputGate inputGate, params Behaviour[] inputs)
    {
        _storageBinder = storageBinder;
        _inputGate = inputGate;
        _inputs = inputs;
    }

    private void Update()
    {
        if (_storageBinder.BlocksGameplay != _isBlocked)
        {
            _isBlocked = !_isBlocked;
            _inputGate.Set(this, _isBlocked, _inputs);
        }
    }
}
