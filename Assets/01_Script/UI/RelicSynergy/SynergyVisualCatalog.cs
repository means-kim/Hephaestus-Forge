using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Hephaestus Forge/SynergyVisualCatalog")]
public class SynergyVisualCatalog : ScriptableObject
{
    [Serializable]
    private class Entry
    {
        public string Key;
        public Sprite Sprite;
    }

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    public Sprite Get(string key)
    {
        return Array.Find(_entries, item => item.Key == key)?.Sprite;
    }
}
