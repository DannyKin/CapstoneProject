using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Data.Sqlite;

// AI-assisted Dec 6: evaluate a stop without running the full greedy planner.
// No state is committed on the server; the client decides whether to accept the proposal.
public sealed class StopInsertionRequest
{
    public LessonRequest Lesson { get; set; } = new();
    public List<SkillLocation> RemainingWaypoints { get; set; } = new();
    public SkillLocation Stop { get; set; } = new();
    public bool Urgent { get; set; }
}

public static class StopInsertionEndpoint
{
    public const double SmallDetourMinutes = 3;
    private static bool Valid(SkillLocation? p) => p != null && double.IsFinite(p.latitude) &&
        double.IsFinite(p.longitude) && Math.Abs(p.latitude) <= 90 && Math.Abs(p.longitude) <= 180 &&
        (p.latitude != 0 || p.longitude != 0);
    public static bool SamePoint(SkillLocation a, SkillLocation b) =>
        Math.Abs(a.latitude - b.latitude) < 0.000001 && Math.Abs(a.longitude - b.longitude) < 0.000001;

    // Select the cheapest reachable gap; all other points stay in their original order.
    public static int FindBestGap(IReadOnlyList<SkillLocation> path, SkillLocation stop,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> matrix, int firstGap, bool urgent)
    {
        int winner = -1;
        double best = double.PositiveInfinity;
        for (int i = firstGap; i < path.Count - 1 && (!urgent || i == 0); i++)
        {
            if (!matrix.TryGetValue((path[i], stop), out var a) ||
                !matrix.TryGetValue((stop, path[i + 1]), out var b) ||
                !matrix.TryGetValue((path[i], path[i + 1]), out var original)) continue;
            double cost = a.TravelMinutes + b.TravelMinutes - original.TravelMinutes;
            if (double.IsFinite(cost) && cost < best) { best = cost; winner = i; }
        }
        return winner;
    }

    public static async Task<IResult> EvaluateAsync(StopInsertionRequest input, IHttpClientFactory clients,
        IConfiguration config, string contentRoot)
    {
        var lesson = input.Lesson;
        var catalog = new SkillCatalog();
        if (lesson == null || input.RemainingWaypoints == null || !Valid(input.Stop) ||
            lesson.SelectedSkills == null || lesson.CompletedPractice == null || lesson.ParkingPracticeStops == null ||
            lesson.AlongRouteStops == null || lesson.RequiredStops == null ||
            lesson.SelectedSkills.Any(s => s == null || !catalog.Requirements.ContainsKey(s)) ||
            lesson.CompletedPractice.Any(p => !catalog.Requirements.ContainsKey(p.Key) || !double.IsFinite(p.Value) || p.Value < 0) ||
            !double.IsFinite(lesson.SafetyBufferMinutes) || lesson.SafetyBufferMinutes < 0 || lesson.SafetyBufferMinutes > 30)
            return Results.BadRequest("Invalid stop or lesson settings.");
        if (lesson.AvoidHighways && lesson.SelectedSkills.Any(s => s is "Highway" or "Freeway"))
            return Results.BadRequest("Highway avoidance conflicts with Highway or Freeway practice.");
        var start = new SkillLocation { latitude = lesson.StartLatitude, longitude = lesson.StartLongitude, LocationName = "Pickup / current location" };
        var end = new SkillLocation { latitude = lesson.DropOffLatitude ?? 0, longitude = lesson.DropOffLongitude ?? 0, LocationName = "Drop-off" };
        if (!Valid(start) || !Valid(end) || input.RemainingWaypoints.Any(p => !Valid(p)))
            return Results.BadRequest("Valid remaining route coordinates are required.");
        if (lesson.ParkingPracticeStops.Any(p => p == null || !Valid(p.Location) || p.Maneuvers < 1 || p.Maneuvers > 20 ||
            !double.IsFinite(p.PracticeMinutes) || p.PracticeMinutes <= 0 || p.PracticeMinutes > 60) ||
            (lesson.ParkingPracticeStops.Count > 0 && !lesson.SelectedSkills.Contains("Parking")))
            return Results.BadRequest("Invalid planned parking practice.");
        var pending = lesson.RequiredStops.Concat(lesson.AlongRouteStops)
            .Concat(lesson.ParkingPracticeStops.Select(p => p.Location)).ToList();
        if (lesson.UrgentStop != null) pending.Add(lesson.UrgentStop);
        if (pending.Any(p => !Valid(p))) return Results.BadRequest("Invalid pending stop.");
        // A previously required stop cannot silently disappear. Ask for explicit review instead.
        if (pending.Any(p => !input.RemainingWaypoints.Any(q => SamePoint(p, q))))
            return Unavailable("A pending stop is no longer on the remaining waypoint list. Review completed stops or replan.");
        var path = new List<SkillLocation> { start };
        path.AddRange(input.RemainingWaypoints);
        path.Add(end);
        if (path.Any(p => SamePoint(p, input.Stop))) return Results.BadRequest("That location is already on the route or at an endpoint.");
        if (path.Count + 1 > 25 || path.Zip(path.Skip(1)).Any(pair => SamePoint(pair.First, pair.Second)))
            return Unavailable("The remaining route cannot be inserted into the bounded matrix safely.");
        double parkingMinutes = lesson.ParkingPracticeStops.Sum(p => p.PracticeMinutes);
        double AvailableSeconds() => lesson.LessonEndTime.HasValue
            ? (lesson.LessonEndTime.Value - DateTimeOffset.UtcNow).TotalSeconds : (lesson.DurationMinutes ?? 0) * 60.0;
        if (AvailableSeconds() <= (parkingMinutes + lesson.SafetyBufferMinutes) * 60 || AvailableSeconds() > 480 * 60)
            return Unavailable("The remaining time cannot accommodate a stop and the safety buffer.");
        string? key = config["GoogleRoutes:ApiKey"];
        if (string.IsNullOrWhiteSpace(key)) return Results.Problem("Google Routes key is not configured.", statusCode: 503);
        string db = config["RoadData:DatabasePath"] ?? Path.Combine(contentRoot, "MapData", "minnesota-expanded.db");
        bool analyzeRoads = lesson.SelectedSkills.Any(s => s != "Parking");
        if (analyzeRoads && !File.Exists(db)) return Results.Problem("Local road database is unavailable.", statusCode: 503);
        try
        {
            var client = clients.CreateClient();
            var google = new GoogleRoutesService(client, key, lesson.AvoidHighways);
            var analyzer = new FreewayAnalysisService(google, new SkillFinder(clients.CreateClient(), db));
            var generator = new RouteGenerator();
            var matrix = await new RouteMatrixService(client, key).GetRouteSegments(path.Append(input.Stop).ToList());
            // Along-route requests may not displace an earlier urgent stop.
            int firstGap = !input.Urgent && lesson.UrgentStop != null ? 1 : 0;
            if (firstGap == 1 && (path.Count < 3 || !SamePoint(path[1], lesson.UrgentStop!)))
                return Unavailable("The prior urgent stop is no longer first. Review pending stops before replanning.");
            int gap = FindBestGap(path, input.Stop, matrix, firstGap, input.Urgent);
            if (gap < 0) return Unavailable("No reachable insertion gap was found.");
            var candidate = path.ToList(); candidate.Insert(gap + 1, input.Stop);
            // Two detailed route requests, not a candidate discovery/optimization pass.
            var baselineJson = await google.ComputeRouteAsync(Waypoint(start), Waypoint(end), generator.BuildWaypoints(path.Skip(1).Take(path.Count - 2).ToList()));
            var candidateJson = await google.ComputeRouteAsync(Waypoint(start), Waypoint(end), generator.BuildWaypoints(candidate.Skip(1).Take(candidate.Count - 2).ToList()));
            double baselineSeconds = Duration(baselineJson), candidateSeconds = Duration(candidateJson);
            double addedMinutes = (candidateSeconds - baselineSeconds) / 60;
            if (Math.Ceiling(candidateSeconds) + (parkingMinutes + lesson.SafetyBufferMinutes) * 60 > AvailableSeconds())
                return Unavailable("Keeping the remaining stops would exceed the lesson deadline.", addedMinutes);
            var before = analyzeRoads ? analyzer.AnalyzePractice(baselineJson) : new Dictionary<string,double>();
            var after = analyzeRoads ? analyzer.AnalyzePractice(candidateJson) : new Dictionary<string,double>();
            var summary = LessonPlannerEndpoint.BuildPlannedRoute(lesson, catalog, candidate, candidateJson, after,
                candidateSeconds, parkingMinutes, lesson.ParkingPracticeStops.Sum(p => p.Maneuvers), "Updated route", null);
            if (string.IsNullOrWhiteSpace(summary.EncodedPolyline) || summary.NavigationLegs.Count != candidate.Count - 1)
                return Unavailable("The routing provider did not return complete navigation geometry.", addedMinutes);
            var lost = new List<string>(); var reduced = new List<string>();
            foreach (var skill in lesson.SelectedSkills.Distinct().Where(s => s != "Parking"))
            {
                var req = catalog.Requirements[skill]; double done = lesson.CompletedPractice.GetValueOrDefault(skill);
                double old = done + before.GetValueOrDefault(skill), next = done + after.GetValueOrDefault(skill);
                if (old >= req.Minimum && next < req.Minimum) lost.Add(skill);
                if (Math.Min(old, req.Target) - Math.Min(next, req.Target) >= (req.Unit == "Minutes" ? 2 : 1)) reduced.Add(skill);
            }
            if (summary.TotalPlannedSeconds + lesson.SafetyBufferMinutes * 60 > AvailableSeconds())
                return Unavailable("The lesson deadline was reached while analyzing the stop.", addedMinutes);
            summary.Id = "route-1"; summary.IsRecommended = true;
            return Results.Ok(new { CanInsert = true, Route = summary, AddedMinutes = addedMinutes,
                RequiresConfirmation = addedMinutes > SmallDetourMinutes || lost.Count > 0 || reduced.Count > 0,
                LostMinimums = lost, ReducedUsefulSkills = reduced, Reason = "Existing remaining waypoint order preserved; roads may change." });
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine("Stop insertion provider request failed: " + ex.StatusCode);
            return Results.Problem(ex.StatusCode == HttpStatusCode.TooManyRequests ? "Routing rate limit reached. Retry later." : "Routing provider unavailable.", statusCode: 503);
        }
        catch (OperationCanceledException) { return Results.Problem("Stop insertion timed out.", statusCode: 503); }
        catch (SqliteException) { return Results.Problem("Local road database could not be read.", statusCode: 503); }
        catch (JsonException) { return Results.Problem("Invalid routing response.", statusCode: 503); }
        catch (InvalidOperationException ex) { return Unavailable(ex.Message); }
    }

    private static IResult Unavailable(string reason, double? addedMinutes = null) =>
        Results.Ok(new { CanInsert = false, Reason = reason, AddedMinutes = addedMinutes });
    private static object Waypoint(SkillLocation p) => new { location = new { latLng = new { latitude = p.latitude, longitude = p.longitude } } };
    private static double Duration(JsonElement response)
    {
        if (!double.TryParse(response.GetProperty("duration").GetString()?.TrimEnd('s'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value) || value < 0)
            throw new InvalidOperationException("No valid travel estimate was returned.");
        return value;
    }
}
