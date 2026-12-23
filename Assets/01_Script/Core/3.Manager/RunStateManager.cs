using System;
using System.Text.Json;
using Cysharp.Threading.Tasks;

// 여러 기능의 상태가 함께 바뀌는 응답(강화, 판매)을 각 Manager에 나눠 반영한다. 강화 상태는 EnhanceManager가 따로 받는다.
public class RunStateManager
{
    private readonly CurrencyManager _currencyManager;
    private readonly EquipmentManager _equipmentManager;
    private readonly RelicManager _relicManager;
    private readonly SynergyManager _synergyManager;
    private readonly BuffManager _buffManager;
    private readonly ShopManager _shopManager;
    private readonly CodexManager _codexManager;

    public RunStateManager(
        CurrencyManager currencyManager, EquipmentManager equipmentManager, RelicManager relicManager,
        SynergyManager synergyManager, BuffManager buffManager, ShopManager shopManager, CodexManager codexManager = null)
    {
        _currencyManager = currencyManager;
        _equipmentManager = equipmentManager;
        _relicManager = relicManager;
        _synergyManager = synergyManager;
        _buffManager = buffManager;
        _shopManager = shopManager;
        _codexManager = codexManager;
    }

    // 대장간 단계가 정해지거나 오르면 단계와 성장 연출 여부를 알린다.
    public event Action<int, bool> ForgeStageChanged;

    // 새 게임과 이어하기, 다시 맞추기에서 전체 상태를 반영했다.
    public event Action<JsonElement> Restored;

    public int ForgeStage { get; private set; } = 1;

    // 이번 회차의 최고 강화 단계
    public int HighestLevel { get; private set; }

    public UniTask<bool> SaveCodexAsync() =>
        _codexManager?.SaveBeforeLeavingAsync() ?? UniTask.FromResult(true);

    // 새 게임과 이어하기에서 전체 상태를 반영한다. 성장 연출은 하지 않는다.
    public void Restore(JsonElement stateChanges)
    {
        ForgeStage = GetForgeStage(stateChanges);
        ForgeStageChanged?.Invoke(ForgeStage, false);
        Apply(stateChanges, true);
        Restored?.Invoke(stateChanges);
    }

    public void Apply(JsonElement stateChanges)
    {
        Apply(stateChanges, false);
    }

    private void Apply(JsonElement stateChanges, bool isRestored)
    {
        // 장비가 바뀌었다는 알림을 받은 화면이 유물과 버프를 읽으므로 그것부터 반영한다.
        if (stateChanges.TryGetProperty("relics", out _))
        {
            _relicManager.Apply(stateChanges.Deserialize<RelicChangesDto>());
        }

        if (stateChanges.TryGetProperty("synergy", out JsonElement synergy))
        {
            ApplySynergy(stateChanges, synergy.GetProperty("pending").Deserialize<PendingEffectDto[]>());
        }

        HighestLevel = GetProgress(stateChanges)?.HighestLevel ?? HighestLevel;
        _buffManager.ApplyStateChanges(stateChanges);
        _equipmentManager.ApplyStateChanges(stateChanges);
        _currencyManager.ApplyStateChanges(stateChanges);
        // 상점 확률이 영구 성장을 읽으므로 도감을 먼저 반영한다.
        ApplyCodex(stateChanges, isRestored);
        if (stateChanges.TryGetProperty("shop", out JsonElement shop))
        {
            _shopManager.Restore(shop.Deserialize<ShopStateDto>());
        }

        // 대장간 단계는 회차 안에서 내려가지 않는다.
        int forgeStage = GetForgeStage(stateChanges);
        if (forgeStage > ForgeStage)
        {
            ForgeStage = forgeStage;
            ForgeStageChanged?.Invoke(forgeStage, true);
        }
    }

    // 이어하기에서는 이미 끝난 완성 연출을 다시 재생하지 않게 이력도 되돌린다.
    private void ApplyCodex(JsonElement stateChanges, bool isRestored)
    {
        if (_codexManager == null || !stateChanges.TryGetProperty("codex", out JsonElement codex))
        {
            return;
        }

        var state = codex.Deserialize<CodexStateDto>();
        if (isRestored)
        {
            _codexManager.Resume(state);
        }
        else
        {
            _codexManager.Restore(state);
        }
    }

    private void ApplySynergy(JsonElement stateChanges, PendingEffectDto[] pending)
    {
        if (stateChanges.TryGetProperty("synergy_records", out JsonElement records))
        {
            _synergyManager.Restore(records.Deserialize<SynergyRecordDto[]>(), pending);
            return;
        }

        _synergyManager.ApplyPending(pending);
    }

    private int GetForgeStage(JsonElement stateChanges)
    {
        return GetProgress(stateChanges)?.ForgeStage ?? ForgeStage;
    }

    private static RunProgressDto GetProgress(JsonElement stateChanges)
    {
        return stateChanges.TryGetProperty("run", out JsonElement run) ? run.Deserialize<RunProgressDto>() : null;
    }
}
