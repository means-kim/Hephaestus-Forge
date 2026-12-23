public static class DragDropResolver
{
    public static bool CanStart(StorageSlots slots, DragPoint start, int index)
    {
        return start == DragPoint.ActiveEquipment ? slots.CanStore
            : start == DragPoint.StorageSlot && slots.Contains(index) && slots[index] != null;
    }

    public static StorageAction Resolve(StorageSlots slots, DragPoint start, int from, DragPoint end, int to)
    {
        bool isSlot = end == DragPoint.StorageSlot && slots.Contains(to);
        if (start == DragPoint.ActiveEquipment)
        {
            return isSlot ? StoreButtonPolicy.Shortcut(slots, to + 1) : StorageAction.ReturnToOrigin;
        }

        if (start != DragPoint.StorageSlot || !slots.Contains(from))
        {
            return StorageAction.ReturnToOrigin;
        }

        if (slots[from] == null)
        {
            return StorageAction.ReturnToOrigin;
        }

        if (end == DragPoint.Anvil)
        {
            return StoreButtonPolicy.Shortcut(slots, from + 1);
        }

        return isSlot && from != to ? StorageAction.MoveSlot : StorageAction.ReturnToOrigin;
    }
}
