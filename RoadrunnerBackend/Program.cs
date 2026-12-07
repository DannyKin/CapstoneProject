
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
//what i want this page to do: 
//Validate the lesson settings. Determine the start and destination. 
//Call SkillFinder to discover roads.all RouteGenerator to select candidates.
//Prepare the intermediate waypoints.Build the Google Routes request.
//Send the request and return the route.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient();

var app = builder.Build();

app.MapGet("/", () => "Roadrunner backend is running!");

app.MapGet("/health", () => new
{
    Status = "OK",
    App = "Roadrunner"
});

app.MapPost("/route", async (
    LessonRequest settings,
    IHttpClientFactory httpClientFactory,
    IConfiguration config) =>
{   // If both entered addresses match treat it as Same as Start.
    if (!settings.SameAsStart &&
        !string.IsNullOrWhiteSpace(settings.StartAddress) &&
        !string.IsNullOrWhiteSpace(settings.DropOffAddress) &&
        string.Equals(
            settings.StartAddress.Trim(),
            settings.DropOffAddress.Trim(),
            StringComparison.OrdinalIgnoreCase))
    {
        settings.SameAsStart = true;
    }
    string? apiKey = config["GoogleRoutes:ApiKey"];

    if (string.IsNullOrWhiteSpace(apiKey))
        return Results.Problem("Google API key is not configured.");


    if (!settings.SameAsStart &&
    (settings.DropOffLatitude is null ||
     settings.DropOffLongitude is null))
    {
        return Results.BadRequest(
            "Drop-off coordinates are required.");
    }

    if (!settings.SameAsStart &&
        (settings.DropOffLatitude is < -90 or > 90 ||
         settings.DropOffLongitude is < -180 or > 180))
    {
        return Results.BadRequest(
            "Invalid drop-off coordinates.");
    }


    object origin;

    if (!string.IsNullOrWhiteSpace(settings.StartAddress))
    {
        origin = new { address = settings.StartAddress };
    }
    else if (settings.StartLatitude is >= -90 and <= 90 &&
             settings.StartLongitude is >= -180 and <= 180 &&
             (settings.StartLatitude != 0 ||
              settings.StartLongitude != 0))
    {
        origin = new
        {
            location = new
            {
                latLng = new
                {
                    latitude = settings.StartLatitude,
                    longitude = settings.StartLongitude
                }
            }
        };
    }
    else
    {
        return Results.BadRequest("Starting location is missing.");
    }


    object destination;



    if (settings.SameAsStart)
    {
        double latitude = settings.StartLatitude;
        double longitude = settings.StartLongitude;
        if (latitude is < -90 or > 90 ||
         longitude is < -180 or > 180 ||
        (latitude == 0 && longitude == 0))
        {
            return Results.BadRequest(
                "Unable to determine starting coordinates.");
        }

        if (settings.DurationMinutes is null or <= 0)
            return Results.BadRequest("Select a lesson duration.");






        destination = new
        {
            location = new
            {
                latLng = new
                {
                    latitude,
                    longitude
                }
            }
        };
    }
    else
    {
        destination = new
        {
            location = new
            {
                latLng = new
                {
                    latitude = settings.DropOffLatitude!.Value,
                    longitude = settings.DropOffLongitude!.Value
                }
            }
        };
    }




    var overpassClient = httpClientFactory.CreateClient();
    overpassClient.Timeout = TimeSpan.FromSeconds(10);
    var client = httpClientFactory.CreateClient();
    string databasePath =
    config["RoadData:DatabasePath"] ??
    Path.Combine(
        app.Environment.ContentRootPath,
        "MapData",
        "minnesota-expanded.db");

    SkillFinder skillFinder =
        new SkillFinder(overpassClient, databasePath);

    List<SkillLocation> locations;

    try
    {
        locations = await skillFinder.FindSkillLocationsAsync(
            settings.StartLongitude,
            settings.StartLatitude,
            settings.SelectedSkills,
            settings.DurationMinutes ?? 60);
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Overpass error: {ex}");

        return Results.Problem(
            "Roadrunner couldn't retrieve road skill locations. Please try again later.",
            statusCode: 503);
    }

    catch (TaskCanceledException)
    {
        return Results.Problem(
            "The road search took too long. Please try again.",
            statusCode: 503);
    }
    RouteGenerator routeGenerator = new RouteGenerator();

    List<SkillLocation> uniqueLocations =
        routeGenerator.GroupRoundabouts(locations);
    Console.WriteLine($"Unique locations after grouping: {uniqueLocations.Count}");

    List<SkillLocation> candidates = routeGenerator.SelectCandidates(
        uniqueLocations,
        settings.SelectedSkills,
        settings.StartLatitude,
        settings.StartLongitude
    );
    if (candidates.Count == 0 && settings.SelectedSkills.Count > 0)
    {
        return Results.Problem(
            "No matching road locations were found for the selected skills.",
            statusCode: 422);
    }

    SkillLocation pickupLocation = new()
    {
        latitude = settings.StartLatitude,
        longitude = settings.StartLongitude
    };

    SkillLocation dropOffLocation = new()
    {
        latitude = settings.SameAsStart
        ? settings.StartLatitude
        : settings.DropOffLatitude!.Value,

        longitude = settings.SameAsStart
        ? settings.StartLongitude
        : settings.DropOffLongitude!.Value
    };

    int maximumCandidates =
    Math.Max(0, Math.Min(
        10, 25 - 2 - settings.RequiredStops.Count));

    List<SkillLocation> filteredCandidates =
        routeGenerator.FilterCandidates(
            candidates,
            settings.SelectedSkills,
            pickupLocation,
            dropOffLocation,
            maximumCandidates);

    Console.WriteLine(
        $"Filtered candidates: {filteredCandidates.Count}");

    List<SkillLocation> allLocations = new()
{
    pickupLocation,
    dropOffLocation
};

    allLocations.AddRange(filteredCandidates);
    allLocations.AddRange(settings.RequiredStops);
    if (allLocations.Count > 25)
    {
        return Results.BadRequest(
            "Too many locations to calculate the route.");
    }

    RouteMatrixService matrixService = new(client, apiKey);

    GoogleRoutesService googleRoutesService = new(client, apiKey);

    FreewayAnalysisService freewayAnalysisService =
        new(googleRoutesService, skillFinder);

    SkillCatalog skillCatalog = new();

    var routeSegments =
        await matrixService.GetRouteSegments(allLocations);

    if (pickupLocation.latitude == dropOffLocation.latitude &&
    pickupLocation.longitude == dropOffLocation.longitude)
    {
        routeSegments[(pickupLocation, dropOffLocation)] =
            new RouteSegment
            {
                TravelMinutes = 0,
                FreewayMinutes = 0
            };
    }
    else if (!routeSegments.ContainsKey(
        (pickupLocation, dropOffLocation)))
    {
        return Results.Problem(
            "Unable to calculate a route to the drop-off location.",
            statusCode: 422);
    }

    List<SkillLocation> optimizedRoute;

    try
    {
        optimizedRoute =
            await routeGenerator.GenerateLessonRouteAsync(
                pickupLocation,
                dropOffLocation,
                filteredCandidates,
                settings.SelectedSkills,
                routeSegments,
                skillCatalog.Requirements,
                settings.DurationMinutes ?? 60,
                5,
                freewayAnalysisService,
                settings.RequiredStops,
                settings.FillTime);
    }
    catch (InvalidOperationException ex)
    {
        return Results.Problem(
            ex.Message,
            statusCode: 422);
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Routing error: {ex}");

        return Results.Problem(
            "Unable to calculate the lesson route.",
            statusCode: 503);
    }


    List<SkillLocation> selectedWaypoints =
        optimizedRoute
            .Skip(1)
            .Take(optimizedRoute.Count - 2)
            .ToList();

    List<object> intermediateWaypoints =
        routeGenerator.BuildWaypoints(selectedWaypoints);

    Console.WriteLine(
        $"Filtered candidates: {filteredCandidates.Count}");

    Console.WriteLine(
    $"Detailed API requests used: " +
    $"{freewayAnalysisService.DetailedRequestsUsed}");

    foreach (SkillLocation location in filteredCandidates)
    {
        Console.WriteLine(
            $"Candidate: {location.LocationName} | " +
            $"{string.Join(", ", location.SkillTypes)} | " +
            $"{location.latitude}, {location.longitude}");
    }

    Console.WriteLine($"Road locations found: {locations.Count}");
    Console.WriteLine($"Candidates selected: {candidates.Count}");
    Console.WriteLine($"Waypoints sent to Google: {intermediateWaypoints.Count}");


    var requestBody = new
    {
        origin,
        destination,
        intermediates = intermediateWaypoints,
        travelMode = "DRIVE",
        routingPreference = "TRAFFIC_AWARE",
        polylineQuality = "HIGH_QUALITY"
    };
    using var request = new HttpRequestMessage(
    HttpMethod.Post,
    "https://routes.googleapis.com/directions/v2:computeRoutes");

    request.Headers.Add("X-Goog-Api-Key", apiKey);
    request.Headers.Add(
        "X-Goog-FieldMask",
        "routes.duration," +
        "routes.distanceMeters," +
        "routes.polyline.encodedPolyline," +
        "routes.legs.steps.distanceMeters," +
        "routes.legs.steps.staticDuration," +
        "routes.legs.steps.polyline.encodedPolyline," +
        "routes.legs.steps.navigationInstruction.maneuver");

    request.Content = JsonContent.Create(requestBody);

    try
    {
        using var response = await client.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            string googleError = await response.Content.ReadAsStringAsync();

            Console.WriteLine($"Google Routes error: {googleError}");

            return Results.Problem(
                $"Google routing request failed: {response.StatusCode}");
        }
        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync());
        Console.WriteLine($"Google response: {json.RootElement.GetRawText()}");

        if (!json.RootElement.TryGetProperty("routes", out var routes) ||
        routes.GetArrayLength() == 0)
        {
            return Results.NotFound(
               "Google could not calculate a route for these locations.");
        }



        var route = routes[0];

        Dictionary<string, double> skillMinutes =
    freewayAnalysisService.AnalyzeSkillMinutes(route);

        skillMinutes = skillMinutes
            .Where(entry => settings.SelectedSkills.Contains(entry.Key))
            .ToDictionary(entry => entry.Key, entry => entry.Value);

        double freewaySeconds =
            skillMinutes.GetValueOrDefault("Freeway", 0) * 60;

        ManeuverAnalyzer maneuverAnalyzer = new();

        List<RouteStep> finalRouteSteps =
            RouteStepParser.ParseSteps(route);
        foreach (RouteStep step in finalRouteSteps)
        {
            Console.WriteLine(
                $"Maneuver: {step.Maneuver}");
        }

        Dictionary<string, int> skillCounts = new();

        if (settings.SelectedSkills.Contains("Roundabouts"))
        {
            skillCounts["Roundabouts"] =
                maneuverAnalyzer.CountRoundabouts(finalRouteSteps);
        }
        if (settings.SelectedSkills.Contains("OneWays"))
        {
            FreewayAnalyzer analyzer = new();

            List<GeoPoint> routePoints =
                PolylineDecoder.DecodePolyline(
                    route.GetProperty("polyline")
                         .GetProperty("encodedPolyline")
                         .GetString() ?? "");

            var bounds = analyzer.GetRouteBounds(routePoints);

            var geometry = skillFinder.FindSkillGeometry(
                bounds.South,
                bounds.West,
                bounds.North,
                bounds.East,
                new List<string> { "OneWays" });

            skillCounts["OneWays"] =
                maneuverAnalyzer.CountOneWayLeftTurns(
                    finalRouteSteps,
                    geometry["OneWays"]);
        }

        var skillProgress = settings.SelectedSkills
    .Distinct()
    .Select(skill =>
    {
        var requirement = skillCatalog.Requirements[skill];

        bool isMeasured =
        skillMinutes.ContainsKey(skill) ||
        skillCounts.ContainsKey(skill);

        double planned = skillMinutes.ContainsKey(skill)
        ? skillMinutes[skill]
        : skillCounts.GetValueOrDefault(skill, 0);

        return new
        {
            Skill = skill,
            Unit = requirement.Unit,
            IsMeasured = isMeasured,
            Planned = Math.Round(planned, 2),
            Minimum = requirement.Minimum,
            Target = requirement.Target,

            MinimumMet = isMeasured &&
            planned >= requirement.Minimum,

            TargetMet = isMeasured &&
            planned >= requirement.Target,

            RemainingMinimum = Math.Max(
            0, requirement.Minimum - planned),

            RemainingTarget = Math.Max(
            0, requirement.Target - planned)
        };
    }).ToList();



        string duration = route.GetProperty("duration").GetString() ?? "0s";

        double seconds = double.Parse(
            duration.TrimEnd('s'),
            CultureInfo.InvariantCulture);
        double maximumRouteSeconds =
        Math.Max(0, (settings.DurationMinutes ?? 60) - 5) * 60;

        if (seconds > maximumRouteSeconds)
        {
            return Results.Problem(
                "The final route exceeds the available lesson time.",
                statusCode: 422);
        }

        return Results.Ok(new
        {
            DistanceMeters = route.TryGetProperty("distanceMeters", out var distance)
            ? distance.GetInt32()
            : 0,
            DurationSeconds = (int)Math.Ceiling(seconds),
            FreewayDurationSeconds = freewaySeconds,
            SkillMinutes = skillMinutes,
            SkillCounts = skillCounts,
            SkillProgress = skillProgress,
            EncodedPolyline = route
                .GetProperty("polyline")
                .GetProperty("encodedPolyline")
                .GetString()
        });
    }
    catch (HttpRequestException ex)
    {
        Console.WriteLine($"Google Routes error: {ex}");

        return Results.Problem(
            "Google Routes couldn't calculate the driving route.",
            statusCode: 503);
    }
    catch (TaskCanceledException)
    {
        return Results.Problem(
            "Google Routes took too long to respond.",
            statusCode: 503);
    }
});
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
    public List<string> SelectedSkills { get; set; } = new List<string>();

    public List<SkillLocation> RequiredStops { get; set; } = new();

    public bool FillTime { get; set; } = false;


}
