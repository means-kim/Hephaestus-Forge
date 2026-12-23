using System;
using UnityEngine;

// 콘텐츠 ID의 앞 글자로 카탈로그를 골라 아이콘을 찾는다. 없으면 null이다.
[Serializable]
public class ContentIcons
{
    private const string EquipmentIdPrefix = "EQ-";
    private const string EquipmentKeyPrefix = "equipment_";

    [SerializeField] private EquipmentVisualCatalog _equipments;
    [SerializeField] private RelicAssetCatalog _relics;
    [SerializeField] private SynergyVisualCatalog _synergies;
    [SerializeField] private BuffVisualCatalog _buffs;

    public Sprite GetEquipment(string assetKey)
    {
        return _equipments.GetSprite(assetKey);
    }

    public Sprite GetRelic(string assetKey)
    {
        return _relics.GetIcon(assetKey);
    }

    public Sprite GetContent(string contentId)
    {
        // 장비의 에셋 키는 ID와 번호가 같다.
        if (contentId.StartsWith(EquipmentIdPrefix, StringComparison.Ordinal))
        {
            return GetEquipment(EquipmentKeyPrefix + contentId.Substring(EquipmentIdPrefix.Length));
        }

        return contentId[0] switch
        {
            'R' => GetRelic(contentId),
            'S' => _synergies.Get(contentId),
            'B' => _buffs.Get(contentId),
            _ => null
        };
    }
}
