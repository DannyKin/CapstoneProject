using System.Collections.Generic;

public class SkillCatalog
{
    public Dictionary<string, SkillRequirements> Requirements = new();


    public SkillCatalog()
    {
        Requirements.Add("Roundabouts", new SkillRequirements
        {
            SkillName = "Roundabouts",
            Minimum = 2,
            Target = 3,
            Unit = "Roundabouts"
        });

        Requirements.Add("Freeway", new SkillRequirements
        {
            SkillName = "Freeway",
            Minimum = 10,
            Target = 20,
            Unit = "Minutes"
        });

        Requirements.Add("OneWays", new SkillRequirements
        {
            SkillName = "OneWays",
            Minimum = 3,
            Target = 5,
            Unit = "Left Turns"
        });
    }
}