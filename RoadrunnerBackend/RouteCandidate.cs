using System.Collections.Generic;

public class RouteCandidate
{
    public SkillLocation Location { get; set; } = new();

    public Dictionary<string, double> AvailablePractice { get; set; } = new();

    public double InsertionCost { get; set; } = 0;

    public double Score { get; set; } = 0;

    public int InsertionIndex {get; set;} = 0; 

}