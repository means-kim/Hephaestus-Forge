using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Hephaestus Forge/Relic Asset Catalog")]
public class RelicAssetCatalog : ScriptableObject
{
    [Serializable]
    private class Entry
    {
        [SerializeField] private string _assetKey;
        [SerializeField] private Sprite _icon;
        [SerializeField] private AudioClip _sound;
        [SerializeField] private Sprite _accent;

        public string Key => _assetKey;
        public Sprite Icon => _icon;
        public AudioClip Sound => _sound;
        public Sprite Accent => _accent;
    }

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    public Sprite GetIcon(string key, string relicId = null)
    {
        var icon = Find(key)?.Icon;
        return icon != null ? icon : Find(relicId)?.Icon;
    }

    public AudioClip GetSound(string key) => Find(key)?.Sound;
    public Sprite GetAccent(string key) => Find(key)?.Accent;

    private Entry Find(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        return Array.Find(_entries, entry => entry?.Key == key);
    }
}
