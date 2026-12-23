using System;
using UnityEngine;

// 시트의 분할 순서는 Editor에서 확정한다. 화면은 기존 연출 시간만 전달한다.
public sealed class GameFeelArtCatalog : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public string Id;
        public Sprite[] Frames;
        public AnimationClip Clip;

        public Sprite FrameAt(float seconds)
        {
            if (Frames == null || Frames.Length == 0)
            {
                return null;
            }
            if (Frames.Length == 1)
            {
                return Frames[0];
            }
            if (Clip == null || seconds < 0)
            {
                return null;
            }
            int index = Mathf.FloorToInt(seconds * Clip.frameRate);
            if (Clip.isLooping)
            {
                index %= Frames.Length;
            }
            return index >= 0 && index < Frames.Length ? Frames[index] : null;
        }
    }

    [SerializeField] private Entry[] _entries = Array.Empty<Entry>();

    public Entry Find(string id)
    {
        if (_entries == null || string.IsNullOrEmpty(id))
        {
            return null;
        }
        foreach (var entry in _entries)
        {
            if (entry?.Id == id)
            {
                return entry;
            }
        }
        return null;
    }

#if UNITY_EDITOR
    public int Count => _entries?.Length ?? 0;

    internal void SetEntries(Entry[] entries) => _entries = entries;
#endif
}
