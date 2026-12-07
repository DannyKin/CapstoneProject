
using System.Text.Json;

public class FreewayAnalysisService
{
    private readonly GoogleRoutesService googleRoutesService;
    private readonly SkillFinder skillFinder;
    private readonly FreewayAnalyzer analyzer = new();

    private const int MaximumDetailedRequests = 40;

    public int DetailedRequestsUsed { get; private set; } = 0;

    public bool CanAnalyzeSegments(int requiredRequests)
    {
        return DetailedRequestsUsed + requiredRequests
            <= MaximumDetailedRequests;
    }

    private readonly Dictionary<
        (double, double, double, double), double>
        freewayCache = new();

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


    public async Task<Dictionary<string, double>> GetSkillMinutesAsync(
        SkillLocation origin,
        SkillLocation destination,
        RouteSegment segment)
    {
        if (segment.SkillMinutes != null)
        {
            return segment.SkillMinutes;
        }

        if (origin.latitude == destination.latitude &&
            origin.longitude == destination.longitude)
        {
            segment.SkillMinutes = new();
            return segment.SkillMinutes;
        }
        if (!CanAnalyzeSegments(1))
        {
            throw new InvalidOperationException(
                "Detailed route request budget exhausted.");
        }

        DetailedRequestsUsed++;

        JsonElement route =
            await googleRoutesService.ComputeRouteAsync(
                BuildWaypoint(origin),
                BuildWaypoint(destination),
                new List<object>());

        segment.SkillMinutes = AnalyzeSkillMinutes(route);

        return segment.SkillMinutes;
    }

    public Dictionary<string, double> AnalyzeSkillMinutes(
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

        var skillGeometry = skillFinder.FindSkillGeometry(
            bounds.South,
            bounds.West,
            bounds.North,
            bounds.East,
            durationSkills);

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

        return skillMinutes;
    }

    public async Task<double> GetFreewayMinutesAsync(
        SkillLocation origin,
        SkillLocation destination,
        RouteSegment segment)
    {
        var key = (
            origin.latitude,
            origin.longitude,
            destination.latitude,
            destination.longitude
        );

        if (segment.FreewayMinutes.HasValue)
        {
            return segment.FreewayMinutes.Value;
        }

        if (freewayCache.TryGetValue(key, out double cachedMinutes))
        {
            segment.FreewayMinutes = cachedMinutes;
            return cachedMinutes;
        }

        if (origin.latitude == destination.latitude &&
            origin.longitude == destination.longitude)
        {
            segment.FreewayMinutes = 0;
        }
        else
        {
            JsonElement route =
                await googleRoutesService.ComputeRouteAsync(
                    BuildWaypoint(origin),
                    BuildWaypoint(destination),
                    new List<object>());

            segment.FreewayMinutes =
                await AnalyzeRouteAsync(route);
        }

        freewayCache[key] = segment.FreewayMinutes.Value;

        return segment.FreewayMinutes.Value;
    }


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

