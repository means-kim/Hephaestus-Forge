using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Hephaestus Forge/BuffVisualCatalog")]
public class BuffVisualCatalog : ScriptableObject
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
        foreach (Entry entry in _entries)
        {
            if (entry.Key == key)
            {
                return entry.Sprite;
            }
        }
        return null;
    }
}
