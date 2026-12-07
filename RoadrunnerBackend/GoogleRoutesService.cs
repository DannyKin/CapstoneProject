
using System.Net.Http.Json;
using System.Text.Json;

public class GoogleRoutesService
{
    private readonly HttpClient httpClient;
    private readonly string apiKey;

    public GoogleRoutesService(
        HttpClient httpClient,
        string apiKey)
    {
        this.httpClient = httpClient;
        this.apiKey = apiKey;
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
