using System;

// 활성 장비의 표시 값을 화면에 넘긴다. 활성 장비가 없으면 null이다.
public class GetActiveEquipmentDisplayUseCase
{
    private readonly EquipmentManager _equipmentManager;

    public GetActiveEquipmentDisplayUseCase(EquipmentManager equipmentManager)
    {
        _equipmentManager = equipmentManager;
        _equipmentManager.Changed += Notify;
    }

    public event Action<EquipmentDisplay> Changed;

    public EquipmentDisplay Execute()
    {
        return _equipmentManager.GetDisplay(_equipmentManager.Active);
    }

    private void Notify()
    {
        Changed?.Invoke(Execute());
    }
}
