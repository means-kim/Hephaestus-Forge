using System;
using System.Collections.Generic;
using System.Linq;

public enum GameFeelResult
{
    None, Success, GreatSuccess, Failure, Slip, GreatFailure, Destroyed, Protected, Replaced
}

[Flags]
public enum GameFeelEvent
{
    None = 0,
    Final = 1,
    Guaranteed = 2,
    Growth = 4,
    Milestone = 8,
    Record = 16,
    Combo = 32,
    Blessing = 64,
    Registration = 128,
    Category = 256,
    FullCodex = 512,
    Birth = 1024
}

public enum GameFeelSlotKind
{
    Rebirth, Protection, Legendary, FirstSynergy, RepeatSynergy, Buff, Normal, Passive
}

public readonly struct GameFeelSlot
{
    public GameFeelSlot(GameFeelSlotKind kind, int index, string id)
    {
        Kind = kind;
        Index = index;
        Id = id;
    }

    public GameFeelSlotKind Kind { get; }
    public int Index { get; }
    public string Id { get; }
}

// 기존 기능이 검증한 응답과 적용 전 상태를 한 요청 단위로 복사한다.
public sealed class GameFeelInput
{
    public GameFeelInput(string runId, string requestId, GameFeelResult result = GameFeelResult.None,
        GameFeelEvent events = GameFeelEvent.None, IEnumerable<GameFeelSlot> slots = null,
        string equipmentId = null, int beforeLevel = 0, int level = 0, int beforeCombo = 0, int combo = 0,
        int beforeHighest = 0, int highest = 0, long goldDelta = 0, long gold = 0, int etherDelta = 0,
        int ether = 0, bool restored = false, bool confirmed = true)
    {
        RunId = runId;
        RequestId = requestId;
        Result = result;
        Events = events;
        Slots = Array.AsReadOnly(slots?.OrderBy(slot => slot.Kind).ToArray() ?? Array.Empty<GameFeelSlot>());
        EquipmentId = equipmentId;
        BeforeLevel = beforeLevel;
        Level = level;
        BeforeCombo = beforeCombo;
        Combo = combo;
        BeforeHighest = beforeHighest;
        Highest = highest;
        GoldDelta = goldDelta;
        Gold = gold;
        EtherDelta = etherDelta;
        Ether = ether;
        Restored = restored;
        Confirmed = confirmed;
    }

    public string RunId { get; }
    public string RequestId { get; }
    public GameFeelResult Result { get; }
    public GameFeelEvent Events { get; }
    public IReadOnlyList<GameFeelSlot> Slots { get; }
    public string EquipmentId { get; }
    public int BeforeLevel { get; }
    public int Level { get; }
    public int BeforeCombo { get; }
    public int Combo { get; }
    public int BeforeHighest { get; }
    public int Highest { get; }
    public long GoldDelta { get; }
    public long Gold { get; }
    public int EtherDelta { get; }
    public int Ether { get; }
    public bool Restored { get; }
    public bool Confirmed { get; }

    public bool Has(GameFeelEvent flag) => (Events & flag) != 0;
}
