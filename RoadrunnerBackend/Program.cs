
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
    string.IsNullOrWhiteSpace(settings.DropOffAddress))
    {
        return Results.BadRequest("Enter a drop-off address.");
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
            address = settings.DropOffAddress
        };
    }

    


        var overpassClient = httpClientFactory.CreateClient();
        overpassClient.Timeout = TimeSpan.FromSeconds(10);
        var client = httpClientFactory.CreateClient();  
        SkillFinder skillFinder = new SkillFinder(overpassClient);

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
        List<object> intermediateWaypoints =
            routeGenerator.BuildWaypoints(candidates);
            Console.WriteLine($"Road locations found: {locations.Count}");
            Console.WriteLine($"Candidates selected: {candidates.Count}");
            Console.WriteLine($"Waypoints sent to Google: {intermediateWaypoints.Count}");


        var requestBody = new
        {
            origin,
            destination,
            intermediates = intermediateWaypoints,
            travelMode = "DRIVE",
            routingPreference = "TRAFFIC_AWARE"
        };
                using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://routes.googleapis.com/directions/v2:computeRoutes");

        request.Headers.Add("X-Goog-Api-Key", apiKey);
        request.Headers.Add(
            "X-Goog-FieldMask",
            "routes.duration,routes.distanceMeters,routes.polyline.encodedPolyline");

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

            string duration = route.GetProperty("duration").GetString() ?? "0s";

            double seconds = double.Parse(
                duration.TrimEnd('s'),
                CultureInfo.InvariantCulture);

            return Results.Ok(new
            {
                DistanceMeters = route.TryGetProperty("distanceMeters", out var distance)
                ? distance.GetInt32()
                : 0,
                DurationSeconds = (int)Math.Ceiling(seconds),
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
string? testApiKey =
    app.Configuration["GoogleRoutes:ApiKey"];

if (string.IsNullOrWhiteSpace(testApiKey))
{
    Console.WriteLine("Google API key is missing.");
}
else
{
    using HttpClient testClient = new();
    using HttpClient overpassTestClient = new();

    SkillFinder testSkillFinder = new(overpassTestClient);
    RouteGenerator testGenerator = new();
    SkillCatalog testCatalog = new();

    RouteMatrixService matrixService = new(
        testClient,
        testApiKey);

    SkillLocation pickup = new()
    {
        LocationName = "Pickup",
        latitude = 44.6497,
        longitude = -93.2427
    };

    SkillLocation dropOff = new()
    {
        LocationName = "Drop-off",
        latitude = pickup.latitude,
        longitude = pickup.longitude
    };

    List<string> selectedSkills = new()
    {
        "Roundabouts"
    };

    List<SkillLocation> locations =
        await testSkillFinder.FindSkillLocationsAsync(
            pickup.longitude,
            pickup.latitude,
            selectedSkills,
            120);

    List<SkillLocation> uniqueLocations =
        testGenerator.GroupRoundabouts(locations);

    List<SkillLocation> candidates =
        testGenerator.SelectCandidates(
            uniqueLocations,
            selectedSkills,
            pickup.latitude,
            pickup.longitude);

    List<SkillLocation> filteredCandidates =
        testGenerator.FilterCandidates(
            candidates,
            selectedSkills,
            pickup,
            dropOff);

    Console.WriteLine($"Locations found: {locations.Count}");
    Console.WriteLine($"Unique locations: {uniqueLocations.Count}");
    Console.WriteLine($"Filtered candidates: {filteredCandidates.Count}");

    List<SkillLocation> allLocations = new()
    {
        pickup
    };

    allLocations.AddRange(filteredCandidates);
    allLocations.Add(dropOff);

    var testSegments =
        await matrixService.GetRouteSegments(allLocations);

    // Pickup and drop-off are at the same coordinates
    testSegments[(pickup, dropOff)] = new RouteSegment
    {
        TravelMinutes = 0,
        FreewayMinutes = 0
    };

    Console.WriteLine($"Matrix segments: {testSegments.Count}");

    List<SkillLocation> testRoute =
        testGenerator.GenerateLessonRoute(
            pickup,
            dropOff,
            filteredCandidates,
            selectedSkills,
            testSegments,
            testCatalog.Requirements,
            120,
            5);

    Console.WriteLine("GENERATED REAL LESSON ROUTE:");

    double totalMinutes = 0;

    for (int i = 0; i < testRoute.Count; i++)
    {
        SkillLocation location = testRoute[i];

        Console.WriteLine(
            $"{location.LocationName} " +
            $"({location.latitude}, {location.longitude})");

        if (i > 0)
        {
            totalMinutes +=
                testSegments[(testRoute[i - 1], location)]
                    .TravelMinutes;
        }
    }

    Console.WriteLine($"Total driving time: {totalMinutes:F2} minutes");
}
    app.Run();

    public class LessonRequest
    {
        public string StartAddress { get; set; } = "";
        public double StartLatitude { get; set; }
        public double StartLongitude { get; set; }
        public bool SameAsStart { get; set; }
        public string DropOffAddress { get; set; } = "";
        public int? DurationMinutes { get; set; }
        public List<string> SelectedSkills { get; set; } = new List<string>();
    }
