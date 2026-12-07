namespace Roadrunner;

public class LessonSettings
{
    public string StartLocationType { get; set; } = "CurrentLocation";
    public string StartAddress { get; set; } = "";
    public bool SameAsStart { get; set; } = true;
    public string DropOffAddress { get; set; } = "";
    public int? DurationMinutes { get; set; }
    public TimeSpan? DropOffTime { get; set; }
    public List<string> AdditionalStops { get; set; } = new();
    public List<RouteWaypoint> AlongRouteStops { get; set; } = new();
    public RouteWaypoint? UrgentStop { get; set; }
    public Dictionary<string, double> CompletedPractice { get; set; } = new();
    public List<string> SelectedSkills { get; set; } = new();
    public double StartLatitude { get; set; }
    public double StartLongitude { get; set; }
    public double? DropOffLatitude { get; set; }
    public double? DropOffLongitude { get; set; }
    public DateTimeOffset? LessonEndTime { get; set; }
    public bool FillTime { get; set; }
    public bool AvoidHighways { get; set; }
    public int RouteOptions { get; set; } = 3;
    public string ParkingAddress { get; set; } = "";
    public List<ParkingPracticeStop> ParkingPracticeStops { get; set; } = new();
}
public class RouteWaypoint
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string LocationName { get; set; } = "";
    public List<string> SkillTypes { get; set; } = new();
}
public class ParkingPracticeStop
{
    public RouteWaypoint Location { get; set; } = new();
    public int Maneuvers { get; set; }
    public double PracticeMinutes { get; set; }
}
