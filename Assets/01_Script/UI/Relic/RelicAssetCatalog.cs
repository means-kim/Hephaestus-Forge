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
        [SerializeField] private ParticleSystem _particles;

        public string Key => _assetKey;
        public Sprite Icon => _icon;
        public AudioClip Sound => _sound;
        public ParticleSystem Particles => _particles;
    }

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    public Sprite GetIcon(string key) => Find(key)?.Icon;
    public AudioClip GetSound(string key) => Find(key)?.Sound;
    public ParticleSystem GetParticles(string key) => Find(key)?.Particles;

    private Entry Find(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        return Array.Find(_entries, entry => entry?.Key == key);
    }
}
