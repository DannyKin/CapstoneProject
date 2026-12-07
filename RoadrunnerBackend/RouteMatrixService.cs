using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

public class RouteMatrixService
{
    private readonly HttpClient httpClient;
    private readonly string apiKey;

    public RouteMatrixService(
        HttpClient httpClient,
        string apiKey)
    {
        this.httpClient = httpClient;
        this.apiKey = apiKey;
    }

    public async Task<Dictionary<(SkillLocation, SkillLocation), RouteSegment>>
        GetRouteSegments(
            List<SkillLocation> allLocations)
    {
        Dictionary<(SkillLocation, SkillLocation), RouteSegment>
            routeSegments = new();

        // Check matrix size
        if (allLocations.Count > 25)
        {
            throw new ArgumentException(
                "Too many locations for a single route matrix.");
        }

        if (allLocations.Count == 0)
        {
            return routeSegments;
        }

        // Format locations for Google
        var matrixLocations = allLocations.Select(location => new
        {
            waypoint = new
            {
                location = new
                {
                    latLng = new
                    {
                        latitude = location.latitude,
                        longitude = location.longitude
                    }
                }
            }
        }).ToList();

        // Create request body
        var requestBody = new
        {
            origins = matrixLocations,
            destinations = matrixLocations,
            travelMode = "DRIVE",
            routingPreference = "TRAFFIC_AWARE"
        };

        // Create HTTP request
        using HttpRequestMessage request = new(
            HttpMethod.Post,
            "https://routes.googleapis.com/distanceMatrix/v2:computeRouteMatrix");

        request.Headers.Add("X-Goog-Api-Key", apiKey);

        request.Headers.Add(
            "X-Goog-FieldMask",
            "originIndex,destinationIndex,duration,status,condition");

        request.Content = JsonContent.Create(requestBody);

        // Send request to Google
        using HttpResponseMessage response =
            await httpClient.SendAsync(request);

        response.EnsureSuccessStatusCode();

        string responseJson =
            await response.Content.ReadAsStringAsync();

        using JsonDocument document =
            JsonDocument.Parse(responseJson);

        // Process each returned route segment
        foreach (JsonElement element in document.RootElement.EnumerateArray())
        {
            // Skip unsuccessful segments
            if (element.TryGetProperty("status", out JsonElement status)
                && status.TryGetProperty("code", out JsonElement code)
                && code.GetInt32() != 0)
            {
                continue;
            }

            // Skip unreachable routes
            if (!element.TryGetProperty(
                "condition", out JsonElement condition)
                || condition.GetString() != "ROUTE_EXISTS")
            {
                continue;
            }

            // Retrieve location indexes
            int originIndex =
                element.GetProperty("originIndex").GetInt32();

            int destinationIndex =
                element.GetProperty("destinationIndex").GetInt32();

            // Skip routes from a location to itself
            if (originIndex == destinationIndex)
            {
                continue;
            }

            // Retrieve driving duration
            if (!element.TryGetProperty(
                "duration", out JsonElement durationElement))
            {
                continue;
            }

            string duration = durationElement.GetString() ?? "";

            // Convert seconds to minutes
            if (!double.TryParse(
                duration.TrimEnd('s'),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double seconds))
            {
                continue;
            }

            double travelMinutes = seconds / 60.0;

            // Retrieve original SkillLocation objects
            SkillLocation origin =
                allLocations[originIndex];

            SkillLocation destination =
                allLocations[destinationIndex];

            // Save the segment
            routeSegments[(origin, destination)] = new RouteSegment
            {
                TravelMinutes = travelMinutes,
                FreewayMinutes = null
            };
        }

        return routeSegments;
    }
}
