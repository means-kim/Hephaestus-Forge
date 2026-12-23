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

    // 건너뛴 구간은 재생하지 않는다. 도착한 외형의 최초 진입만 강조한다.
    public static float AccentSeconds(int arrival, IReadOnlyCollection<int> firstReached)
    {
        foreach (int index in firstReached)
        {
            if (index == arrival)
            {
                return index switch
                {
                    1 => 0.4f,
                    3 => 0.5f,
                    6 => 0.7f,
                    10 => 1f,
                    15 => 1.5f,
                    _ => 0.3f
                };
            }
        }

        return 0;
    }

    // 전설과 신화에 막 들어선 외형에만 마법진을 깐다. 건너뛴 등급의 마법진은 재생하지 않는다.
    public static string CircleId(int arrival)
    {
        return arrival switch
        {
            10 => "FX21",
            15 => "FX22",
            _ => null
        };
    }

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
