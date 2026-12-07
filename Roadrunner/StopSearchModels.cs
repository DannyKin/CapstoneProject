namespace Roadrunner;

public class StopInsertionRequest
{
    public LessonSettings Lesson { get; set; } = new();
    public List<RouteWaypoint> RemainingWaypoints { get; set; } = new();
    public RouteWaypoint Stop { get; set; } = new();
    public bool Urgent { get; set; }
}
public class StopInsertionResult
{
    public bool CanInsert { get; set; }
    public RouteResult? Route { get; set; }
    public double? AddedMinutes { get; set; }
    public bool RequiresConfirmation { get; set; }
    public List<string> LostMinimums { get; set; } = new();
    public List<string> ReducedUsefulSkills { get; set; } = new();
    public string Reason { get; set; } = "";
}
public record PlacesSearchRequest(string Query, double Latitude, double Longitude);
public record PlaceSearchResult(string Name, string Address, double Latitude, double Longitude, string Attribution);
