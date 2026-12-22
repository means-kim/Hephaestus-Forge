using System.Collections.Generic;

// 강화 전후 단계를 비교하고 재생할 장비 연출을 고른다.
public class EquipmentEvolutionDiff
{
    private const int FinalLevel = 100;

    private readonly int _toLevel;

    public EquipmentEvolutionDiff(EquipmentAppearanceResolver resolver, int fromLevel, int toLevel)
    {
        _toLevel = toLevel;
        IsAppearanceChanged = resolver.GetIndex(fromLevel) != resolver.GetIndex(toLevel);
        IsGradeChanged = resolver.GetGrade(fromLevel) != resolver.GetGrade(toLevel);
    }

    public bool IsAppearanceChanged { get; }

    public bool IsGradeChanged { get; }

    // 두 목록은 서버 응답의 first_reached_indices와 special_boundaries다.
    // 재도달과 하락은 연출 없이 외형만 바뀌고, 10단위 특수 연출이 있으면 진화 연출은 생략한다.
    public EquipmentEffect GetEffect(IReadOnlyCollection<int> firstReachedIndices, IReadOnlyCollection<int> specialBoundaries)
    {
        if (_toLevel == FinalLevel)
        {
            return EquipmentEffect.FinalEvolution;
        }

        bool isFirstReached = firstReachedIndices.Count > 0;
        return isFirstReached && specialBoundaries.Count == 0 ? EquipmentEffect.Evolution : EquipmentEffect.None;
    }
}
