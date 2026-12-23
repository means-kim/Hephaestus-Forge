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

    // SH05 셰이더와 MK05를 묶은 머티리얼. 빌드에 셰이더가 빠지지 않게 직접 참조한다.
    [SerializeField] private Material _flowMaterial;
    [SerializeField] private GameFeelArtCatalog _gameFeelArt;

    public GameObject DistortionPrefab => _distortionPrefab;

    public Material FlowMaterial => _flowMaterial;

    public Sprite FindEffect(string id)
    {
        return _gameFeelArt == null ? null : _gameFeelArt.Find(id)?.FrameAt(0);
    }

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
        // MK05를 이 장비의 검신에 맞추는 이동량. 단위는 원본 픽셀이고 위쪽이 양수다.
        [SerializeField] private Vector2 _flowOffset;

        public string AssetKey => _assetKey;

        public Sprite Sprite => _sprite;

        // 희귀 미만은 비워 둔다.
        public SpriteRenderer AuraPrefab => _auraPrefab;

        public ParticleSystem ParticlePrefab => _particlePrefab;

        public Vector2 FlowOffset => _flowOffset;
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
