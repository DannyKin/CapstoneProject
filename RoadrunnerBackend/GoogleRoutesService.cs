
using System.Net.Http.Json;
using System.Text.Json;

public class GoogleRoutesService
{
    private readonly HttpClient httpClient;
    private readonly string apiKey;
    private readonly bool avoidHighways;
    // Process-wide rolling window. Google project quota also includes other clients.
    private static readonly object RequestLock = new();
    private static readonly Queue<DateTimeOffset> RecentRequests = new();
    private const int LocalRequestsPerMinute = 50;

    private static void ReserveRequest()
    {
        lock (RequestLock)
        {
            var now = DateTimeOffset.UtcNow;
            while (RecentRequests.Count > 0 && now - RecentRequests.Peek() >= TimeSpan.FromMinutes(1))
                RecentRequests.Dequeue();
            if (RecentRequests.Count >= LocalRequestsPerMinute)
                throw new HttpRequestException("Local detailed route request limit reached.", null,
                    System.Net.HttpStatusCode.TooManyRequests);
            RecentRequests.Enqueue(now);
        }
    }

    public GoogleRoutesService(
        HttpClient httpClient,
        string apiKey, bool avoidHighways = false)
    {
        this.httpClient = httpClient;
        this.apiKey = apiKey;
        this.avoidHighways = avoidHighways;
    }

    public async Task<JsonElement> ComputeRouteAsync(
        object origin,
        object destination,
        List<object> intermediateWaypoints)
    {
        var requestBody = new
        {
            origin,
            destination,
            intermediates = intermediateWaypoints,
            travelMode = "DRIVE",
            routingPreference = "TRAFFIC_AWARE",
            routeModifiers = new { avoidHighways },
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
            "routes.legs.steps.navigationInstruction.maneuver," +
            "routes.legs.steps.navigationInstruction.instructions");

        request.Content = JsonContent.Create(requestBody);

        ReserveRequest();
        using var response =
            await httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            string errorBody =
                await response.Content.ReadAsStringAsync();

            Console.WriteLine(
                $"Google Routes error: {errorBody}");
        }
        response.EnsureSuccessStatusCode();

        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync());

        if (!json.RootElement.TryGetProperty(
                "routes", out var routes) ||
            routes.GetArrayLength() == 0)
        {
            throw new InvalidOperationException(
                "Google could not calculate a route.");
        }

        return routes[0].Clone();
    }
}
