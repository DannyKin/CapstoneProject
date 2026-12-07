// Deterministic local checks. No Google API or SQLite file is needed.
public static class PlannerSelfTests
{
    private static int passed;
    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        passed++;
        Console.WriteLine("PASS: " + label);
    }
    private static SkillLocation Point(double longitude, string name, params string[] skills) => new()
    { latitude = 44.65, longitude = longitude, LocationName = name, SkillTypes = skills.ToList() };
    public static async Task RunAsync()
    {
        var generator = new RouteGenerator();
        Check(generator.CalculatePracticeBenefit(0, 5, 5, 15) > generator.CalculatePracticeBenefit(5, 5, 5, 15), "minimum progress is rewarded more strongly");
        Check(generator.CanInsertCandidate(20, 10, 5, 5) && !generator.CanInsertCandidate(20, 10, 5.1, 5), "lesson time boundary");
        var a = Point(-93.25, "start"); var b = Point(-93.24, "end");
        var r = Point(-93.23, "residential", "Residential"); var h = Point(-93.22, "highway", "Highway");
        var urgent = Point(-93.21, "urgent");
        var points = new[] { a, b, r, h, urgent };
        var matrix = new Dictionary<(SkillLocation, SkillLocation), RouteSegment>();
        foreach (var from in points)
            foreach (var to in points.Where(p => p != from))
                matrix[(from,to)] = new RouteSegment { TravelMinutes = 5, SkillPractice = new() };
        matrix[(a,r)].SkillPractice!["Residential"] = 5;
        matrix[(a,h)].SkillPractice!["Highway"] = 5;
        matrix[(urgent,r)].SkillPractice!["Residential"] = 5;
        var requirements = new SkillCatalog().Requirements;
        using var http = new HttpClient();
        var service = new FreewayAnalysisService(new GoogleRoutesService(http, "not-used"), new SkillFinder(http));
        var skills = new List<string> { "Residential", "Highway" };
        var candidates = new List<SkillLocation> { r, h };
        var route = await generator.GenerateLessonRouteAsync(a,b,candidates,skills,matrix,requirements,15,5,service,
            skillWeights: new Dictionary<string,double> { ["Highway"] = 5 });
        Check(route.Count == 3 && route[1] == h, "weighted greedy insertion prefers highway when only one candidate fits");
        route = await generator.GenerateLessonRouteAsync(a,b,candidates,skills,matrix,requirements,20,5,service,
            new List<SkillLocation> { urgent }, true, firstInsertionGap: 1);
        Check(route.Count >= 3 && route[1] == urgent && route[^1] == b, "urgent stop remains first during optimization and Fill Time");
        Check(service.DetailedRequestsUsed == 0, "cached practice requires no detailed API requests");
        var remaining = generator.GetRemainingRequirements(new LessonState { SelectedSkills = skills,
            CompletedPractice = new() { ["Residential"] = 7 } }, requirements);
        Check(remaining["Residential"].Minimum == 0 && remaining["Residential"].Target == 3 && remaining["Residential"].Unit == "Minutes", "remaining requirements preserve progress and unit");
        var analyzer = new FreewayAnalyzer();
        var start = new GeoPoint { Latitude = 44.65, Longitude = -93.25 };
        var end = new GeoPoint { Latitude = 44.65, Longitude = -93.249 };
        var forward = new RoadSegment { Start = start, End = end, RequiresSameDirection = true };
        var reverse = new RoadSegment { Start = end, End = start };
        Check(!analyzer.IsRoadMatch(reverse, forward, false), "one-way matching rejects reverse direction");
        forward.RequiresSameDirection = false;
        Check(analyzer.IsRoadMatch(reverse, forward, false), "two-way matching allows reverse direction");
        var maneuvers = new ManeuverAnalyzer();
        Check(maneuvers.CountRoundabouts(new() { new() { Maneuver = "ROUNDABOUT_RIGHT" },
            new() { Maneuver = "ROUNDABOUT_RIGHT" }, new() { Maneuver = "STRAIGHT" },
            new() { Maneuver = "ROUNDABOUT_LEFT" } }) == 2, "roundabout instruction grouping");
        var optionA = new PlannedRoute { TotalPlannedSeconds = 2400, SkillProgress = new() {
            new() { Skill = "Roundabouts", Unit = "Roundabouts", Planned = 9, Target = 3, MinimumMet = true, TargetMet = true },
            new() { Skill = "OneWays", Unit = "Left Turns", Planned = 1, Target = 5 } } };
        var optionB = new PlannedRoute { TotalPlannedSeconds = 2410, SkillProgress = new() {
            new() { Skill = "Roundabouts", Unit = "Roundabouts", Planned = 11, Target = 3, MinimumMet = true, TargetMet = true },
            new() { Skill = "OneWays", Unit = "Left Turns", Planned = 1, Target = 5 } } };
        Check(!LessonPlannerEndpoint.MeaningfullyDifferent(optionA, optionB), "surplus roundabouts do not create a meaningful alternative");
        optionB.SkillProgress[1].Planned = 2;
        Check(LessonPlannerEndpoint.MeaningfullyDifferent(optionA, optionB), "additional useful one-way turn distinguishes alternatives");
        Console.WriteLine($"{passed} local checks passed.");
    }
}
