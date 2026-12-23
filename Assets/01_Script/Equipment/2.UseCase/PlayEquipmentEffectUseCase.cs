using System;
using Cysharp.Threading.Tasks;

// 강화·판매·보관함이 정한 장비 연출을 화면에 요청하고 끝날 때까지 기다린다.
public class PlayEquipmentEffectUseCase
{
    private const float SaleSeconds = 0.2f;

    private readonly EquipmentManager _equipmentManager;

    public PlayEquipmentEffectUseCase(EquipmentManager equipmentManager)
    {
        _equipmentManager = equipmentManager;
    }

    // 각 화면은 자기가 맡은 연출이 아니면 바로 끝낸다.
    public event Func<EquipmentEffect, UniTask> Requested;

    public event Action FinalEvolutionCompleted;

    public event Action<Guid, float> Growth;

    public event Action EquipmentChanged
    {
        add => _equipmentManager.Changed += value;
        remove => _equipmentManager.Changed -= value;
    }

    public Guid? ActiveId => _equipmentManager.Active?.InstanceId;
    public int? ActiveLevel => _equipmentManager.Active?.CurrentLevel;

    // 지금 단계가 전설·신화의 첫 단계일 때만 있다.
    public string GrowthCircleId => ActiveLevel is int level
        ? EquipmentEvolutionDiff.CircleId(_equipmentManager.CreateResolver().GetIndex(level))
        : null;

    public void ShowGrowth(Guid equipmentId, int level, int[] firstReached)
    {
        if (ActiveId != equipmentId || ActiveLevel != level)
        {
            return;
        }
        if (firstReached.Length == 0)
        {
            return;
        }

        int arrival = _equipmentManager.CreateResolver().GetIndex(level);
        float seconds = EquipmentEvolutionDiff.AccentSeconds(arrival, firstReached);
        if (seconds > 0)
        {
            Growth?.Invoke(equipmentId, seconds);
        }
    }

    // EquipmentManager에 최신 상태를 적용한 뒤 부른다.
    public async UniTask ExecuteAsync(EquipmentEffect effect)
    {
        if (effect == EquipmentEffect.None)
        {
            return;
        }

        if (Requested != null)
        {
            Delegate[] handlers = Requested.GetInvocationList();
            var plays = new UniTask[handlers.Length];
            for (int i = 0; i < handlers.Length; i++)
            {
                plays[i] = ((Func<EquipmentEffect, UniTask>)handlers[i])(effect);
            }
            await UniTask.WhenAll(plays);
        }

        if (effect == EquipmentEffect.FinalEvolution)
        {
            FinalEvolutionCompleted?.Invoke();
        }
    }

    public float GetNewEquipmentSeconds(EquipmentEffect effect)
    {
        return effect == EquipmentEffect.NewEquipmentAfterSale ? SaleSeconds : _equipmentManager.Config.NewEquipmentDuration;
    }

    // 최종 진화 연출이 보여 줄 99강과 100강의 외형
    public (string BeforeKey, string AfterKey) GetFinalEvolutionAssetKeys()
    {
        int maxLevel = _equipmentManager.Config.MaxLevel;
        EquipmentAppearanceResolver resolver = _equipmentManager.CreateResolver();
        return (resolver.GetDefinition(maxLevel - 1).AssetKey, resolver.GetDefinition(maxLevel).AssetKey);
    }
}
