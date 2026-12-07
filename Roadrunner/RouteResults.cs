namespace Roadrunner;

public class RouteResult
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public bool IsRecommended { get; set; }
    public int DistanceMeters { get; set; }
    public int DurationSeconds { get; set; }
    public int TotalPlannedSeconds { get; set; }
    public double ParkingPracticeMinutes { get; set; }
    public string EncodedPolyline { get; set; } = "";
    public List<NavigationLegData> NavigationLegs { get; set; } = new();
    public List<RouteWaypoint> Waypoints { get; set; } = new();
    public List<SkillProgress> SkillProgress { get; set; } = new();
}
public class SkillProgress
{
    public string Skill { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool IsMeasured { get; set; }
    public double Completed { get; set; }
    public double RemainingMinimum { get; set; }
    public double RemainingTarget { get; set; }
    public double Planned { get; set; }
    public double Minimum { get; set; }
    public double Target { get; set; }
    public bool MinimumMet { get; set; }
    public bool TargetMet { get; set; }
    public bool IsPlannedOnly { get; set; }
}
public class RouteResponse
{
    public List<RouteResult> Routes { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public DateTimeOffset LessonEndTime { get; set; }
}

public class NavigationLegData { public List<NavigationStepData> Steps { get; set; } = new(); }
public class NavigationStepData
{
    public string Instruction { get; set; } = "";
    public string Maneuver { get; set; } = "";
    public string EncodedPolyline { get; set; } = "";
    public int DistanceMeters { get; set; }
    public double DurationSeconds { get; set; }
}
