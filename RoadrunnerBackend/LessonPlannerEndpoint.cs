using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Net;
using Microsoft.Data.Sqlite;

public static class LessonPlannerEndpoint
{
    private static bool ValidPoint(SkillLocation? p) => p != null &&
        double.IsFinite(p.latitude) && double.IsFinite(p.longitude) &&
        p.latitude >= -90 && p.latitude <= 90 && p.longitude >= -180 && p.longitude <= 180 &&
        (p.latitude != 0 || p.longitude != 0);
    private static bool SamePoint(SkillLocation a, SkillLocation b) =>
        a.latitude == b.latitude && a.longitude == b.longitude;
    private static object Waypoint(SkillLocation p) => new { location = new { latLng = new { latitude = p.latitude, longitude = p.longitude } } };
    private static string Signature(IEnumerable<SkillLocation> route) => string.Join(";", route.Select(p =>
        FormattableString.Invariant($"{p.latitude:F6},{p.longitude:F6}")));
    private static string Label(string skill) => skill switch
    {
        "OneWays" => "One-way left turns", "BackRoads" => "Back roads", _ => skill
    };

    public static bool MeaningfullyDifferent(PlannedRoute a, PlannedRoute b)
    {
        if (Math.Abs(a.TotalPlannedSeconds - b.TotalPlannedSeconds) >= 300) return true;
        return a.SkillProgress.Any(x =>
        {
            var y = b.SkillProgress.FirstOrDefault(s => s.Skill == x.Skill);
            if (y == null || x.Skill == "Parking") return false;
            if (x.MinimumMet != y.MinimumMet || x.TargetMet != y.TargetMet) return true;
            // Extra practice above target alone is not a useful distinction.
            return Math.Abs(Math.Min(x.Planned, x.Target) - Math.Min(y.Planned, y.Target))
                >= (x.Unit == "Minutes" ? 2 : 1);
        });
    }

    // Shared summary builder: one interpretation of skill units for full plans and stop insertions.
    public static PlannedRoute BuildPlannedRoute(LessonRequest settings, SkillCatalog catalog,
        List<SkillLocation> route, JsonElement response, Dictionary<string,double> practice,
        double driveSeconds, double parkingMinutes, int parkingCount, string name, string? focus)
    {
        string polyline = response.GetProperty("polyline").GetProperty("encodedPolyline").GetString() ?? "";
        int distance = response.TryGetProperty("distanceMeters", out var d) ? d.GetInt32() : 0;
        var summary = new PlannedRoute { Name = name, FocusSkill = focus, DistanceMeters = distance,
            DurationSeconds = (int)Math.Ceiling(driveSeconds), ParkingPracticeMinutes = parkingMinutes,
            TotalPlannedSeconds = (int)Math.Ceiling(driveSeconds + parkingMinutes * 60),
            EncodedPolyline = polyline, Waypoints = route.ToList(), NavigationLegs = NavigationPayload.Read(response) };
        foreach (var skill in settings.SelectedSkills.Distinct())
        {
            var req = catalog.Requirements[skill];
            double completed = settings.CompletedPractice.GetValueOrDefault(skill, 0);
            bool isParking = skill == "Parking";
            bool isCount = skill == "Roundabouts" || skill == "OneWays" || isParking;
            bool measured = !isParking && practice.ContainsKey(skill);
            double planned = isParking ? parkingCount : practice.GetValueOrDefault(skill, 0);
            double total = completed + planned;
            if (!isParking && isCount) summary.SkillCounts[skill] = (int)planned;
            if (isParking && parkingCount > 0) summary.SkillCounts[skill] = parkingCount;
            if (!isCount) summary.SkillMinutes[skill] = planned;
            summary.SkillProgress.Add(new SkillProgressResult { Skill = skill, Unit = req.Unit,
                IsMeasured = measured, IsPlannedOnly = isParking && parkingCount > 0,
                Completed = Math.Round(completed, 2), Planned = Math.Round(planned, 2),
                Minimum = req.Minimum, Target = req.Target,
                MinimumMet = total >= req.Minimum, TargetMet = total >= req.Target,
                RemainingMinimum = Math.Round(Math.Max(0, req.Minimum - total), 2),
                RemainingTarget = Math.Round(Math.Max(0, req.Target - total), 2) });
        }
        summary.FreewayDurationSeconds = summary.SkillMinutes.GetValueOrDefault("Freeway", 0) * 60;
        return summary;
    }

    public static async Task<IResult> PlanAsync(LessonRequest settings, IHttpClientFactory clients,
        IConfiguration config, string contentRoot, bool replan = false)
    {
        var catalog = new SkillCatalog();
        if (settings.SelectedSkills == null || settings.RequiredStops == null ||
            settings.AlongRouteStops == null || settings.CompletedPractice == null ||
            settings.ParkingPracticeStops == null)
            return Results.BadRequest("Skill and stop collections cannot be null.");
        var skills = settings.SelectedSkills.Distinct().ToList();
        if (skills.Any(s => s == null || !catalog.Requirements.ContainsKey(s)))
            return Results.BadRequest("Unknown driving skill.");
        if (settings.AvoidHighways && skills.Any(s => s is "Highway" or "Freeway"))
            return Results.BadRequest("Highway avoidance conflicts with selected Highway or Freeway practice.");
        if (settings.CompletedPractice.Any(x => !catalog.Requirements.ContainsKey(x.Key) ||
            !double.IsFinite(x.Value) || x.Value < 0))
            return Results.BadRequest("Completed practice must contain valid skills and nonnegative values.");
        if (settings.RouteOptions < 1 || settings.RouteOptions > 3 ||
            !double.IsFinite(settings.SafetyBufferMinutes) || settings.SafetyBufferMinutes < 0 ||
            settings.SafetyBufferMinutes > 30)
            return Results.BadRequest("Choose 1–3 route options and a safety buffer of 0–30 minutes.");
        if (replan && settings.LessonEndTime == null)
            return Results.BadRequest("Replanning requires the original LessonEndTime (with time zone).");
        if (replan && settings.SameAsStart)
            return Results.BadRequest("Replanning requires the original drop-off coordinates, not SameAsStart.");
        bool sameAsStart = !replan && (settings.SameAsStart ||
            (!string.IsNullOrWhiteSpace(settings.StartAddress) &&
            string.Equals(settings.StartAddress.Trim(), settings.DropOffAddress?.Trim(), StringComparison.OrdinalIgnoreCase)));
        var pickup = new SkillLocation { latitude = settings.StartLatitude, longitude = settings.StartLongitude, LocationName = "Pickup / current location" };
        var dropoff = new SkillLocation { latitude = sameAsStart ? pickup.latitude : settings.DropOffLatitude ?? 0,
            longitude = sameAsStart ? pickup.longitude : settings.DropOffLongitude ?? 0, LocationName = "Drop-off" };
        if (!ValidPoint(pickup) || !ValidPoint(dropoff) || (!sameAsStart &&
            (settings.DropOffLatitude == null || settings.DropOffLongitude == null)))
            return Results.BadRequest("Valid pickup and drop-off coordinates are required.");
        if (settings.LessonEndTime == null && (settings.DurationMinutes == null || settings.DurationMinutes <= 0))
            return Results.BadRequest("Select a positive lesson duration or supply LessonEndTime.");
        double available = settings.LessonEndTime.HasValue ?
            (settings.LessonEndTime.Value - DateTimeOffset.UtcNow).TotalMinutes : settings.DurationMinutes!.Value;
        if (!double.IsFinite(available) || available <= settings.SafetyBufferMinutes || available > 480)
            return Results.BadRequest("Lesson time must exceed the safety buffer and be at most 480 minutes.");
        if (settings.RequiredStops.Any(p => !ValidPoint(p)) || settings.AlongRouteStops.Any(p => !ValidPoint(p)) ||
            (settings.UrgentStop != null && !ValidPoint(settings.UrgentStop)) ||
            settings.ParkingPracticeStops.Any(p => p == null || !ValidPoint(p.Location) || p.Maneuvers < 1 || p.Maneuvers > 20 ||
                !double.IsFinite(p.PracticeMinutes) || p.PracticeMinutes <= 0 || p.PracticeMinutes > 60))
            return Results.BadRequest("All stops require valid coordinates; parking also requires 1–20 maneuvers and positive practice time.");
        if (settings.ParkingPracticeStops.Count > 0 && !skills.Contains("Parking"))
            return Results.BadRequest("Select Parking before adding parking practice stops.");
        double parkingMinutes = settings.ParkingPracticeStops.Sum(p => p.PracticeMinutes);
        int parkingCount = settings.ParkingPracticeStops.Sum(p => p.Maneuvers);
        double drivingBudget = available - parkingMinutes;
        if (drivingBudget <= settings.SafetyBufferMinutes)
            return Results.BadRequest("Parking time leaves no driving time after the safety buffer.");
        string? apiKey = config["GoogleRoutes:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey)) return Results.Problem("Google API key is not configured.");
        string db = config["RoadData:DatabasePath"] ?? Path.Combine(contentRoot, "MapData", "minnesota-expanded.db");
        var roadSkills = skills.Where(s => s != "Parking").ToList();
        if (roadSkills.Count > 0 && !File.Exists(db))
            return Results.Problem("Expanded road database is unavailable. Configure RoadData:DatabasePath.", statusCode: 503);

        // Required stops keep their supplied order; urgent is locked first.
        var required = new List<SkillLocation>();
        if (settings.UrgentStop != null) required.Add(settings.UrgentStop);
        required.AddRange(settings.RequiredStops);
        var flexible = settings.AlongRouteStops.Concat(settings.ParkingPracticeStops.Select(p => p.Location)).ToList();
        // Use a canonical object for each stop, so reference-keyed matrix lookups remain valid.
        var canonical = new List<SkillLocation> { pickup, dropoff };
        SkillLocation Canonical(SkillLocation p)
        {
            var existing = canonical.FirstOrDefault(x => SamePoint(x, p));
            if (existing != null) return existing;
            canonical.Add(p); return p;
        }
        required = required.Select(Canonical).Where(p => !ReferenceEquals(p, pickup) && !ReferenceEquals(p, dropoff)).Distinct().ToList();
        flexible = flexible.Select(Canonical).Where(p => !ReferenceEquals(p, pickup) && !ReferenceEquals(p, dropoff) && !required.Contains(p)).Distinct().ToList();
        // Do not silently omit a requested stop at the endpoints. Such a stop needs a separate user decision.
        if (settings.UrgentStop != null && (SamePoint(settings.UrgentStop, pickup) || SamePoint(settings.UrgentStop, dropoff)) ||
            settings.RequiredStops.Concat(settings.AlongRouteStops).Concat(settings.ParkingPracticeStops.Select(x => x.Location))
            .Any(p => SamePoint(p, pickup) || SamePoint(p, dropoff)))
            return Results.BadRequest("A requested stop coincides with pickup or drop-off. Complete it separately or choose another location.");
        if (canonical.Count > 25) return Results.BadRequest("Too many required locations for the route matrix.");
        int firstGap = settings.UrgentStop != null ? 1 : 0;
        var generator = new RouteGenerator();
        var overpass = clients.CreateClient(); overpass.Timeout = TimeSpan.FromSeconds(10);
        var finder = new SkillFinder(overpass, db);
        var client = clients.CreateClient();
        var google = new GoogleRoutesService(client, apiKey, settings.AvoidHighways);
        var analyzer = new FreewayAnalysisService(google, finder);
        var warnings = new List<string>();
        if (settings.AvoidHighways) warnings.Add("Highway avoidance is a preference, not a guarantee; route matrix estimates may include highways.");
        if (skills.Contains("Parking") && settings.ParkingPracticeStops.Count == 0)
            warnings.Add("Parking needs instructor-approved locations and practice time; automatic parking discovery is not available.");
        try
        {
            var totalTimer = Stopwatch.StartNew();
            var phaseTimer = Stopwatch.StartNew();
            List<SkillLocation> locations = roadSkills.Count == 0 ? new() :
                await finder.FindSkillLocationsAsync(pickup.longitude, pickup.latitude, roadSkills, (int)Math.Ceiling(available));
            var unique = generator.GroupRoundabouts(locations);
            var candidates = generator.SelectCandidates(unique, roadSkills, pickup.latitude, pickup.longitude)
                .Where(p => !canonical.Any(q => SamePoint(p, q))).ToList();
            int maximumCandidates = Math.Max(0, Math.Min(settings.FillTime ? 16 : 10, 25 - canonical.Count));
            var filtered = generator.FilterCandidates(candidates, roadSkills, pickup, dropoff, maximumCandidates, settings.FillTime);
            var allLocations = canonical.Concat(filtered).ToList();
            foreach (var skill in roadSkills.Where(s => !filtered.Any(p => p.SkillTypes.Contains(s))))
                warnings.Add($"No separate candidate for {Label(skill)}; incidental practice may still occur.");
            long discoveryMs = phaseTimer.ElapsedMilliseconds;
            phaseTimer.Restart();
            var matrix = await new RouteMatrixService(client, apiKey).GetRouteSegments(allLocations);
            long matrixMs = phaseTimer.ElapsedMilliseconds;
            foreach (var a in allLocations)
                foreach (var b in allLocations.Where(b => SamePoint(a, b)))
                    matrix[(a,b)] = new RouteSegment { TravelMinutes = 0, FreewayMinutes = 0, SkillPractice = new() };
            // Insert mandatory flexible stops in their cheapest feasible gaps, after any urgent stop.
            var baseRoute = new List<SkillLocation> { pickup };
            baseRoute.AddRange(required); baseRoute.Add(dropoff);
            while (flexible.Count > 0)
            {
                SkillLocation? winner = null; int index = -1; double cost = double.PositiveInfinity;
                foreach (var stop in flexible)
                    for (int i = firstGap; i < baseRoute.Count - 1; i++)
                        if (matrix.TryGetValue((baseRoute[i], stop), out var to) &&
                            matrix.TryGetValue((stop, baseRoute[i+1]), out var from) &&
                            matrix.TryGetValue((baseRoute[i], baseRoute[i+1]), out var original))
                        {
                            double c = to.TravelMinutes + from.TravelMinutes - original.TravelMinutes;
                            if (c < cost) { winner = stop; index = i + 1; cost = c; }
                        }
                if (winner == null) return Results.Problem("Cannot insert all requested stops.", statusCode: 422);
                baseRoute.Insert(index, winner); flexible.Remove(winner);
            }
            required = baseRoute.Skip(1).Take(baseRoute.Count - 2).ToList();
            double baseTime = generator.CalculateRouteTravelTime(baseRoute, matrix);
            if (!double.IsFinite(baseTime) || baseTime + settings.SafetyBufferMinutes > drivingBudget)
                return Results.Problem("Required stops exceed the remaining lesson budget or are unreachable.", statusCode: 422);
            var lessonState = new LessonState { CurrentLocation = pickup, DropOffLocation = dropoff,
                LessonEndTime = settings.LessonEndTime ?? DateTimeOffset.UtcNow.AddMinutes(available),
                SelectedSkills = skills, CompletedPractice = settings.CompletedPractice, RequiredStops = required,
                FillTime = settings.FillTime, SafetyBufferMinutes = settings.SafetyBufferMinutes };
            var remaining = generator.GetRemainingRequirements(lessonState, catalog.Requirements);
            var results = new List<PlannedRoute>();
            var attempted = new HashSet<string>();
            int finalRequests = 0;
            long finalProviderMs = 0;

            async Task AddOption(List<SkillLocation> route, string name, string? focus)
            {
                if (!attempted.Add(Signature(route))) return;
                JsonElement response;
                double driveSeconds;
                Dictionary<string,double> practice;
                string polyline;
                if (route.Count == 2 && SamePoint(route[0], route[1]))
                {
                    // A zero-length route is not a meaningful driving alternative.
                    return;
                }
                if (finalRequests >= 5) return;
                finalRequests++;
                var finalTimer = Stopwatch.StartNew();
                response = await google.ComputeRouteAsync(Waypoint(pickup), Waypoint(dropoff),
                    generator.BuildWaypoints(route.Skip(1).Take(route.Count - 2).ToList()));
                finalProviderMs += finalTimer.ElapsedMilliseconds;
                if (!double.TryParse(response.GetProperty("duration").GetString()?.TrimEnd('s'),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out driveSeconds) ||
                    !double.IsFinite(driveSeconds) || driveSeconds < 0) return;
                double nowAvailable = settings.LessonEndTime.HasValue ?
                    (settings.LessonEndTime.Value - DateTimeOffset.UtcNow).TotalMinutes : available;
                if (Math.Ceiling(driveSeconds) + parkingMinutes * 60 + settings.SafetyBufferMinutes * 60 > nowAvailable * 60)
                { warnings.Add($"{name} rejected: final driving estimate exceeds the deadline."); return; }
                practice = roadSkills.Count > 0 ? analyzer.AnalyzePractice(response) : new();
                polyline = response.GetProperty("polyline").GetProperty("encodedPolyline").GetString() ?? "";
                if (string.IsNullOrWhiteSpace(polyline)) return;
                if (results.Any(r => r.EncodedPolyline == polyline)) return;
                var summary = BuildPlannedRoute(settings, catalog, route, response, practice,
                    driveSeconds, parkingMinutes, parkingCount, name, focus);
                results.Add(summary);
            }
            // Share matrix/cache and reserve a portion of the 40 detailed calls for alternative searches.
            analyzer.RequestCeiling = settings.RouteOptions == 1 ? 40 : 20;
            var balanced = await generator.GenerateLessonRouteAsync(pickup, dropoff, filtered, skills, matrix,
                remaining, drivingBudget,
                    settings.SafetyBufferMinutes + (settings.FillTime ? 5 : 0), analyzer, required, settings.FillTime, null, firstGap);
            await AddOption(balanced, "Balanced", null);
            var priorityOrder = roadSkills.OrderByDescending(skill =>
            {
                var progress = results.FirstOrDefault()?.SkillProgress.FirstOrDefault(x => x.Skill == skill);
                return progress == null ? 1.0 : progress.RemainingMinimum / Math.Max(1, progress.Minimum) +
                    0.25 * progress.RemainingTarget / Math.Max(1, progress.Target);
            }).ToList();
            int attempt = 0;
            foreach (var focus in priorityOrder)
            {
                if (settings.RouteOptions == 1 || results.Count >= settings.RouteOptions || attempt >= 2 || finalRequests >= 4) break;
                attempt++;
                analyzer.RequestCeiling = attempt == 1 ? 30 : 40;
                var weights = new Dictionary<string,double> { [focus] = 5 };
                try
                {
                    var alternative = await generator.GenerateLessonRouteAsync(pickup, dropoff, filtered, skills, matrix,
                        remaining, drivingBudget,
                    settings.SafetyBufferMinutes + (settings.FillTime ? 5 : 0), analyzer, required, settings.FillTime, weights, firstGap);
                    await AddOption(alternative, Label(focus) + " focus", focus);
                }
                catch (HttpRequestException) when (results.Count > 0)
                {
                    warnings.Add("An additional route could not be generated; returning the validated options already found.");
                    break;
                }
                catch (InvalidOperationException) when (results.Count > 0)
                {
                    warnings.Add("An alternative could not be calculated; returning the validated options already found.");
                }
            }
            // Weighted searches can converge, especially with Fill Time. Try a bounded
            // geographic alternative by excluding one previously used optional waypoint.
            // Required stops are never excluded; all results still receive full validation.
            if (results.Count > 0 && results.Count < settings.RouteOptions)
            {
                var pivots = results[0].Waypoints.Where(p => filtered.Contains(p)).Take(2).ToList();
                analyzer.RequestCeiling = 40;
                foreach (var pivot in pivots)
                {
                    if (results.Count >= settings.RouteOptions || finalRequests >= 4) break;
                    try
                    {
                        var alternatePool = filtered.Where(p => !ReferenceEquals(p, pivot)).ToList();
                        var alternate = await generator.GenerateLessonRouteAsync(pickup, dropoff, alternatePool,
                            skills, matrix, remaining, drivingBudget,
                    settings.SafetyBufferMinutes + (settings.FillTime ? 5 : 0),
                            analyzer, required, settings.FillTime, null, firstGap);
                        await AddOption(alternate, "Different practice area", null);
                    }
                    catch (HttpRequestException)
                    {
                        warnings.Add("Additional route search stopped; returning the validated options already found.");
                        break;
                    }
                    catch (InvalidOperationException) { break; }
                }
            }
            // If no distinct feasible plan survived, try the mandatory-only route once.
            if (results.Count == 0) await AddOption(baseRoute, "Required stops only", null);
            // A live replan has a moving time budget while other options are generated.
            if (settings.LessonEndTime.HasValue)
                results = results.Where(r => r.TotalPlannedSeconds + settings.SafetyBufferMinutes * 60 <=
                    (settings.LessonEndTime.Value - DateTimeOffset.UtcNow).TotalSeconds).ToList();
            if (results.Count == 0)
                return Results.Problem("No nonempty route fits the estimated lesson deadline. Try fewer stops or more time.", statusCode: 422);
            // Recommend broad coverage first, then normalized target coverage, then shorter travel.
            results = results.OrderByDescending(r => r.SkillProgress.Count(s => s.MinimumMet))
                .ThenByDescending(r => r.SkillProgress.Sum(s => Math.Clamp(1 - s.RemainingMinimum / Math.Max(1,s.Minimum),0,1)))
                .ThenByDescending(r => r.SkillProgress.Sum(s => Math.Clamp(1 - s.RemainingTarget / Math.Max(1,s.Target),0,1)))
                .ThenBy(r => r.TotalPlannedSeconds).ToList();
            // Label and retain alternatives according to measured outcomes, not search intent.
            var recommended = results[0];
            var distinct = new List<PlannedRoute> { recommended };
            recommended.Name = "Recommended";
            recommended.FocusSkill = null;
            foreach (var option in results.Skip(1))
            {
                if (distinct.Any(existing => !MeaningfullyDifferent(existing, option))) continue;
                var improvement = option.SkillProgress
                    .Where(s => s.Skill != "Parking")
                    .Select(s => new { Progress = s, Gain = s.Planned -
                        (recommended.SkillProgress.FirstOrDefault(x => x.Skill == s.Skill)?.Planned ?? 0) })
                    .Where(x => x.Gain >= (x.Progress.Unit == "Minutes" ? 2 : 1) &&
                        recommended.SkillProgress.Any(r => r.Skill == x.Progress.Skill && !r.TargetMet))
                    .OrderByDescending(x => x.Gain / Math.Max(1, x.Progress.Target)).FirstOrDefault();
                option.FocusSkill = improvement?.Progress.Skill;
                option.Name = improvement != null ? "More " + Label(improvement.Progress.Skill) :
                    (option.TotalPlannedSeconds + 300 <= recommended.TotalPlannedSeconds ? "Shorter route" :
                    "Different practice mix");
                distinct.Add(option);
            }
            results = distinct;
            for (int i = 0; i < results.Count; i++) { results[i].Id = $"route-{i+1}"; results[i].IsRecommended = i == 0; }
            if (results.Count < settings.RouteOptions) warnings.Add("Fewer than the requested number of distinct feasible routes were found within the search budget.");
            if (analyzer.DetailedRequestsUsed >= analyzer.RequestCeiling) warnings.Add("Detailed route analysis budget reached; some candidates were not evaluated.");
            warnings.Add("Practice amounts and arrival times are estimates; parking is instructor-planned, not verified. Follow road rules and current conditions.");
            var best = results[0];
            Console.WriteLine($"Candidates: {filtered.Count}; detailed requests: {analyzer.DetailedRequestsUsed}; final requests: {finalRequests}; options: {results.Count}");
            var timings = new { TotalMs = totalTimer.ElapsedMilliseconds, DiscoveryMs = discoveryMs, MatrixMs = matrixMs, GeometryMs = analyzer.GeometryMilliseconds, MatchingMs = analyzer.MatchingMilliseconds, DetailedProviderMs = analyzer.ProviderMilliseconds, FinalProviderMs = finalProviderMs };
            Console.WriteLine($"Planning timings: {JsonSerializer.Serialize(timings)}");
            // Keep the original flat fields so the existing MAUI client can still show the recommended route.
            return Results.Ok(new { best.DistanceMeters, best.DurationSeconds, best.FreewayDurationSeconds,
                best.SkillMinutes, best.SkillCounts, best.SkillProgress, best.EncodedPolyline,
                best.TotalPlannedSeconds, best.ParkingPracticeMinutes, best.Waypoints,
                RecommendedRouteId = best.Id, Routes = results, Warnings = warnings,
                DetailedRequestsUsed = analyzer.DetailedRequestsUsed, FinalRequestsUsed = finalRequests, Timings = timings,
                LessonEndTime = settings.LessonEndTime ?? DateTimeOffset.UtcNow.AddMinutes(available), SafetyBufferMinutes = settings.SafetyBufferMinutes });
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"Routing request failed: {ex.Message}");
            return Results.Problem(ex.StatusCode == HttpStatusCode.TooManyRequests ?
                "Routing rate limit reached. Retry later; do not repeatedly submit route requests." : "Routing provider unavailable.",
                statusCode: 503);
        }
        catch (OperationCanceledException) { return Results.Problem("Routing request timed out.", statusCode: 503); }
        catch (SqliteException ex) { Console.WriteLine(ex.Message); return Results.Problem("Local road database could not be read.", statusCode: 503); }
        catch (InvalidOperationException ex) { return Results.Problem(ex.Message, statusCode: 422); }
        catch (JsonException ex) { Console.WriteLine(ex.Message); return Results.Problem("Invalid routing provider response.", statusCode: 503); }
    }
}

public class PlannedRoute
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? FocusSkill { get; set; }
    public bool IsRecommended { get; set; }
    public int DistanceMeters { get; set; }
    public int DurationSeconds { get; set; }
    public int TotalPlannedSeconds { get; set; }
    public double ParkingPracticeMinutes { get; set; }
    public double FreewayDurationSeconds { get; set; }
    public string EncodedPolyline { get; set; } = "";
    public List<NavigationLegPayload> NavigationLegs { get; set; } = new();
    public List<SkillLocation> Waypoints { get; set; } = new();
    public Dictionary<string,double> SkillMinutes { get; set; } = new();
    public Dictionary<string,int> SkillCounts { get; set; } = new();
    public List<SkillProgressResult> SkillProgress { get; set; } = new();
}

public class SkillProgressResult
{
    public string Skill { get; set; } = "";
    public string Unit { get; set; } = "";
    public bool IsMeasured { get; set; }
    public bool IsPlannedOnly { get; set; }
    public double Completed { get; set; }
    public double Planned { get; set; }
    public double Minimum { get; set; }
    public double Target { get; set; }
    public bool MinimumMet { get; set; }
    public bool TargetMet { get; set; }
    public double RemainingMinimum { get; set; }
    public double RemainingTarget { get; set; }
}
