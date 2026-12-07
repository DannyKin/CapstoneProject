using System.Diagnostics;

using System.Text.Json;

public class FreewayAnalysisService
{
    private readonly GoogleRoutesService googleRoutesService;
    private readonly SkillFinder skillFinder;
    private readonly FreewayAnalyzer analyzer = new();

    public const int MaximumDetailedRequests = 40;
    // All alternatives share this service and the same matrix segment cache.
    public int RequestCeiling { get; set; } = MaximumDetailedRequests;

    public long GeometryMilliseconds { get; private set; }
    public long MatchingMilliseconds { get; private set; }
    public long ProviderMilliseconds { get; private set; }

    public int DetailedRequestsUsed { get; private set; } = 0;

    public bool CanAnalyzeSegments(int requiredRequests)
    {
        return DetailedRequestsUsed + requiredRequests
            <= Math.Min(RequestCeiling, MaximumDetailedRequests);
    }


    public FreewayAnalysisService(
        GoogleRoutesService googleRoutesService,
        SkillFinder skillFinder)
    {
        this.googleRoutesService = googleRoutesService;
        this.skillFinder = skillFinder;
    }

    public async Task<double> AnalyzeRouteAsync(JsonElement route)
    {
        string encodedPolyline = route
            .GetProperty("polyline")
            .GetProperty("encodedPolyline")
            .GetString() ?? "";

        List<GeoPoint> routePoints =
            PolylineDecoder.DecodePolyline(encodedPolyline);

        var bounds = analyzer.GetRouteBounds(routePoints);

        List<RoadSegment> freewaySegments =
            await skillFinder.FindFreewayGeometryAsync(
                bounds.South,
                bounds.West,
                bounds.North,
                bounds.East);

        List<RouteStep> routeSteps =
            RouteStepParser.ParseSteps(route);

        return analyzer.CalculateFreewayDuration(
            routeSteps, freewaySegments) / 60.0;
    }


    public async Task<Dictionary<string, double>> GetPracticeAsync(
        SkillLocation origin,
        SkillLocation destination,
        RouteSegment segment)
    {
        if (segment.SkillPractice != null)
        {
            return segment.SkillPractice;
        }

        if (origin.latitude == destination.latitude &&
            origin.longitude == destination.longitude)
        {
            segment.SkillPractice = new();
            return segment.SkillPractice;
        }
        if (!CanAnalyzeSegments(1))
        {
            throw new InvalidOperationException(
                "Detailed route request budget exhausted.");
        }

        DetailedRequestsUsed++;

        var providerTimer = Stopwatch.StartNew();
        JsonElement route =
            await googleRoutesService.ComputeRouteAsync(
                BuildWaypoint(origin),
                BuildWaypoint(destination),
                new List<object>());

        ProviderMilliseconds += providerTimer.ElapsedMilliseconds;
        segment.SkillPractice = AnalyzePractice(route);

        return segment.SkillPractice;
    }

    public Dictionary<string, double> AnalyzePractice(
        JsonElement route)
    {
        List<string> durationSkills = new()
    {
        "Freeway",
        "Highway",
        "Residential",
        "City",
        "BackRoads"
    };

        string encodedPolyline = route
            .GetProperty("polyline")
            .GetProperty("encodedPolyline")
            .GetString() ?? "";

        List<GeoPoint> routePoints =
            PolylineDecoder.DecodePolyline(encodedPolyline);

        var bounds = analyzer.GetRouteBounds(routePoints);

        var timer = Stopwatch.StartNew();
        var skillGeometry = skillFinder.FindSkillGeometry(
            bounds.South,
            bounds.West,
            bounds.North,
            bounds.East,
            durationSkills.Append("OneWays").ToList());

        GeometryMilliseconds += timer.ElapsedMilliseconds;
        timer.Restart();
        List<RouteStep> routeSteps =
            RouteStepParser.ParseSteps(route);

        Dictionary<string, double> skillMinutes = new();

        foreach (string skill in durationSkills)
        {
            bool requireSameDirection = skill == "Freeway";

            double minimumMatchMeters =
                skill == "Freeway" ? 200 : 50;

            double seconds = analyzer.CalculateRoadDuration(
                routeSteps,
                skillGeometry[skill],
                requireSameDirection,
                minimumMatchMeters);

            skillMinutes[skill] = seconds / 60.0;
        }

        var maneuvers = new ManeuverAnalyzer();
        skillMinutes["Roundabouts"] = maneuvers.CountRoundabouts(routeSteps);
        skillMinutes["OneWays"] = maneuvers.CountOneWayLeftTurns(
            routeSteps, skillGeometry["OneWays"]);
        MatchingMilliseconds += timer.ElapsedMilliseconds;
        return skillMinutes;
    }

    // Compatibility wrappers: minutes remain minutes, not maneuver counts.
    public Dictionary<string, double> AnalyzeSkillMinutes(JsonElement route) =>
        AnalyzePractice(route).Where(x => x.Key != "Roundabouts" && x.Key != "OneWays")
            .ToDictionary(x => x.Key, x => x.Value);

    public async Task<Dictionary<string, double>> GetSkillMinutesAsync(
        SkillLocation origin, SkillLocation destination, RouteSegment segment) =>
        (await GetPracticeAsync(origin, destination, segment))
            .Where(x => x.Key != "Roundabouts" && x.Key != "OneWays")
            .ToDictionary(x => x.Key, x => x.Value);

    public async Task<double> GetFreewayMinutesAsync(
        SkillLocation origin, SkillLocation destination, RouteSegment segment) =>
        (await GetPracticeAsync(origin, destination, segment))
            .GetValueOrDefault("Freeway", 0);

    public int RequestsNeeded(SkillLocation origin, SkillLocation destination,
        RouteSegment segment) => segment.SkillPractice != null ||
        (origin.latitude == destination.latitude && origin.longitude == destination.longitude)
        ? 0 : 1;

    private object BuildWaypoint(SkillLocation location)
    {
        return new
        {
            location = new
            {
                latLng = new
                {
                    latitude = location.latitude,
                    longitude = location.longitude
                }
            }
        };
    }
}

