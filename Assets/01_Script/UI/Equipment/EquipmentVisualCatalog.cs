using System;
using System.Collections.Generic;
using UnityEngine;

// 기획 데이터의 에셋 키를 실제 에셋으로 바꾼다. 크기와 발광 수치는 기획 데이터에 있다.
[CreateAssetMenu(menuName = "Hephaestus Forge/Equipment Visual Catalog")]
public class EquipmentVisualCatalog : ScriptableObject
{
    [SerializeField] private List<EquipmentVisual> _equipments;
    [SerializeField] private List<FrameVisual> _frames;

    // 초심에만 붙는 공간 왜곡
    [SerializeField] private GameObject _distortionPrefab;

    public GameObject DistortionPrefab => _distortionPrefab;

    // 키가 없으면 null을 돌려준다.
    public EquipmentVisual GetEquipment(string assetKey)
    {
        foreach (var visual in _equipments)
        {
            if (visual.AssetKey == assetKey)
            {
                return visual;
            }
        }
        Missing(assetKey);
        return null;
    }

    public Sprite GetSprite(string assetKey)
    {
        return GetEquipment(assetKey)?.Sprite;
    }

    public Sprite GetFrame(string frameAssetKey)
    {
        foreach (var frame in _frames)
        {
            if (frame.AssetKey == frameAssetKey)
            {
                return frame.Sprite;
            }
        }
        Missing(frameAssetKey);
        return null;
    }

    private void Missing(string key)
    {
        Debug.LogError($"장비 카탈로그에 에셋 키가 없습니다: {key}", this);
    }

    [Serializable]
    public class EquipmentVisual
    {
        [SerializeField] private string _assetKey;
        [SerializeField] private Sprite _sprite;
        [SerializeField] private SpriteRenderer _auraPrefab;
        [SerializeField] private ParticleSystem _particlePrefab;

        public string AssetKey => _assetKey;

        public Sprite Sprite => _sprite;

        // 희귀 미만은 비워 둔다.
        public SpriteRenderer AuraPrefab => _auraPrefab;

        public ParticleSystem ParticlePrefab => _particlePrefab;
    }

    [Serializable]
    public class FrameVisual
    {
        [SerializeField] private string _assetKey;
        [SerializeField] private Sprite _sprite;

        public string AssetKey => _assetKey;

        public Sprite Sprite => _sprite;
    }
}
