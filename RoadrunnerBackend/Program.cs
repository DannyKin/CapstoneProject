using System.Globalization;
using System.Text.Json;

if (args.Contains("--self-test"))
{
    await PlannerSelfTests.RunAsync();
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
var app = builder.Build();
app.MapGet("/", () => "Roadrunner backend is running!");
app.MapGet("/health", () => new { Status = "OK", App = "Roadrunner" });

// All three endpoints use the same planner. Replan/resume are stateless:
// the caller supplies the current position, deadline and completed practice.
app.MapPost("/route", (LessonRequest settings, IHttpClientFactory clients, IConfiguration config) =>
    LessonPlannerEndpoint.PlanAsync(settings, clients, config, app.Environment.ContentRootPath));
app.MapPost("/replan", (LessonRequest settings, IHttpClientFactory clients, IConfiguration config) =>
    LessonPlannerEndpoint.PlanAsync(settings, clients, config, app.Environment.ContentRootPath, true));
app.MapPost("/resume", (LessonRequest settings, IHttpClientFactory clients, IConfiguration config) =>
    LessonPlannerEndpoint.PlanAsync(settings, clients, config, app.Environment.ContentRootPath, true));
app.MapGet("/map", GoogleMapPage.Render);
app.MapPost("/insert-stop", (StopInsertionRequest input, IHttpClientFactory clients, IConfiguration config) =>
    StopInsertionEndpoint.EvaluateAsync(input, clients, config, app.Environment.ContentRootPath));
app.MapPost("/places/search", PlacesSearchEndpoint.SearchAsync);
app.Run();

public class LessonRequest
{
    public string StartAddress { get; set; } = "";
    public double StartLatitude { get; set; }
    public double StartLongitude { get; set; }
    public bool SameAsStart { get; set; }
    public string DropOffAddress { get; set; } = "";
    public double? DropOffLatitude { get; set; }
    public double? DropOffLongitude { get; set; }
    public int? DurationMinutes { get; set; }
    public DateTimeOffset? LessonEndTime { get; set; }
    public List<string> SelectedSkills { get; set; } = new();
    public Dictionary<string, double> CompletedPractice { get; set; } = new();
    public List<SkillLocation> RequiredStops { get; set; } = new();
    public SkillLocation? UrgentStop { get; set; }
    public List<SkillLocation> AlongRouteStops { get; set; } = new();
    public List<ParkingPracticeStop> ParkingPracticeStops { get; set; } = new();
    public bool FillTime { get; set; }
    public bool AvoidHighways { get; set; }
    public int RouteOptions { get; set; } = 3;
    public double SafetyBufferMinutes { get; set; } = 5;
}

// An instructor chooses a legal, suitable practice location and the planned
// maneuvers/dwell time. These are NOT verified completed maneuvers.
public class ParkingPracticeStop
{
    public SkillLocation Location { get; set; } = new();
    public int Maneuvers { get; set; }
    public double PracticeMinutes { get; set; }
}
