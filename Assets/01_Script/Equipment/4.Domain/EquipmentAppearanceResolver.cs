using System;
using System.Collections.Generic;
using System.Linq;

// 강화 단계에 맞는 외형과 등급을 찾는다.
public class EquipmentAppearanceResolver
{
    private readonly IReadOnlyList<EquipmentDefinitionDto> _definitions;
    private readonly IReadOnlyList<EquipmentGradeDto> _grades;
    private readonly int _interval;

    public EquipmentAppearanceResolver(
        IReadOnlyList<EquipmentDefinitionDto> definitions, IReadOnlyList<EquipmentGradeDto> grades, int interval)
    {
        _definitions = definitions;
        _grades = grades;
        _interval = interval;
    }

    public int GetIndex(int level)
    {
        return level / _interval;
    }

    public EquipmentDefinitionDto GetDefinition(int level)
    {
        int index = GetIndex(level);
        return _definitions.Single(definition => definition.AppearanceIndex == index);
    }

    public EquipmentGradeDto GetGradeData(int level)
    {
        return _grades.Last(grade => grade.MinLevel <= level);
    }

    public EquipmentGrade GetGrade(int level)
    {
        return Enum.Parse<EquipmentGrade>(GetGradeData(level).Grade, true);
    }
}
