public class RouteSegment
{
    public double TravelMinutes { get; set; } = 0;

    public double? FreewayMinutes { get; set; } = null;

    public Dictionary<string, double>? SkillPractice
    {
        get;
        set;
    }
}