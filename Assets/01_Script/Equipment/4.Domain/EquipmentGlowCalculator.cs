// 외형 구간 안에서 단계가 오를수록 강해지는 발광과 오라 크기를 계산한다(장비 원문 §10.2).
public class EquipmentGlowCalculator
{
    private readonly EquipmentConfigDto _config;

    public EquipmentGlowCalculator(EquipmentConfigDto config)
    {
        _config = config;
    }

    // 희귀 미만과 초월은 구간 안에서 값이 변하지 않는다.
    public (float Emission, float AuraScale) Calculate(int level, EquipmentGrade grade, float baseEmission)
    {
        if (grade is < EquipmentGrade.Rare or EquipmentGrade.Transcendent)
        {
            return (baseEmission, 1);
        }

        int interval = _config.AppearanceInterval;
        float progress = (float)(level % interval) / (interval - 1);
        return (baseEmission * (1 + (_config.GlowEmissionGain * progress)), 1 + (_config.GlowScaleGain * progress));
    }
}
