using System;

// 장비 하나를 화면에 그릴 때 필요한 값
public class EquipmentDisplay
{
    public EquipmentDisplay(
        EquipmentInstance equipment, EquipmentAppearanceResolver resolver, EquipmentGlowCalculator glowCalculator)
    {
        int level = equipment.CurrentLevel;
        EquipmentDefinitionDto definition = resolver.GetDefinition(level);
        EquipmentGradeDto grade = resolver.GetGradeData(level);
        InstanceId = equipment.InstanceId;
        Level = level;
        NearTransition = resolver.GetIndex(level + 1) != resolver.GetIndex(level);
        Name = definition.Name;
        AssetKey = definition.AssetKey;
        Scale = definition.DisplayScale;
        Grade = resolver.GetGrade(level);
        GradeName = grade.DisplayName;
        GradeColorHex = grade.ColorHex;
        FrameAssetKey = grade.FrameAssetKey;
        HasAura = grade.EnableAura;
        (Emission, AuraScale) = glowCalculator.Calculate(level, Grade, definition.BaseEmission);
    }

    public Guid InstanceId { get; }

    public int Level { get; }

    public bool NearTransition { get; }

    public string Name { get; }

    public string AssetKey { get; }

    public float Scale { get; }

    public EquipmentGrade Grade { get; }

    public string GradeName { get; }

    public string GradeColorHex { get; }

    public string FrameAssetKey { get; }

    public bool HasAura { get; }

    public float Emission { get; }

    public float AuraScale { get; }
}
