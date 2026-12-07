
using System.Collections.Generic;

public class SkillCatalog
{
    public Dictionary<string, SkillRequirements> Requirements = new();

    public SkillCatalog()
    {
        AddSkill("Roundabouts", 2, 3, "Roundabouts");
        AddSkill("Freeway", 10, 20, "Minutes");
        AddSkill("OneWays", 3, 5, "Left Turns");
        AddSkill("Residential", 5, 10, "Minutes");
        AddSkill("Highway", 5, 15, "Minutes");
        AddSkill("City", 5, 15, "Minutes");
        AddSkill("BackRoads", 5, 15, "Minutes");
        AddSkill("Parking", 2, 4, "Maneuvers");
    }

    private void AddSkill(
        string skillName,
        double minimum,
        double target,
        string unit)
    {
        Requirements.Add(skillName, new SkillRequirements
        {
            SkillName = skillName,
            Minimum = minimum,
            Target = target,
            Unit = unit
        });
    }
}
