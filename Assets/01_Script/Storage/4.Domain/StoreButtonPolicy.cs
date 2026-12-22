public static class StoreButtonPolicy
{
    public static StorageAction Resolve(StorageSlots slots)
    {
        if (!slots.CanStore)
        {
            return StorageAction.ShowUnavailable;
        }

        return slots.EmptyCount switch
        {
            0 => StorageAction.OpenFullManagement,
            1 => StorageAction.Store,
            _ => StorageAction.EnterSlotSelection
        };
    }

    public static StorageAction Shortcut(StorageSlots slots, int number)
    {
        if (!slots.Contains(number - 1))
        {
            return StorageAction.None;
        }

        if (!slots.CanStore)
        {
            return StorageAction.ShowUnavailable;
        }

        return slots[number - 1] == null ? StorageAction.Store : StorageAction.ConfirmSwap;
    }
}
