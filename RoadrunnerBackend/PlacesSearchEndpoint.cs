using System.Net.Http.Json;
using System.Text.Json;

// Optional Google Places Text Search (New); no persistent result cache.
public record PlacesSearchRequest(string Query, double Latitude, double Longitude);
public record PlaceSearchResult(string Name, string Address, double Latitude, double Longitude, string Attribution);

public static class PlacesSearchEndpoint
{
    public static async Task<IResult> SearchAsync(PlacesSearchRequest input, IHttpClientFactory clients, IConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(input.Query) || input.Query.Length > 160 ||
            !double.IsFinite(input.Latitude) || !double.IsFinite(input.Longitude) || Math.Abs(input.Latitude) > 90 || Math.Abs(input.Longitude) > 180)
            return Results.BadRequest("Enter a business name or category and a valid search location.");
        string? key = config["GooglePlaces:ApiKey"];
        if (string.IsNullOrWhiteSpace(key)) return Results.Problem("Business search is not configured. Use a street address or configure GooglePlaces:ApiKey.", statusCode: 503);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://places.googleapis.com/v1/places:searchText");
            request.Headers.Add("X-Goog-Api-Key", key);
            request.Headers.Add("X-Goog-FieldMask", "places.displayName,places.formattedAddress,places.location,places.attributions");
            request.Content = JsonContent.Create(new { textQuery = input.Query.Trim(), pageSize = 5,
                locationBias = new { circle = new { center = new { latitude = input.Latitude, longitude = input.Longitude }, radius = 12000.0 } } });
            using var response = await clients.CreateClient().SendAsync(request);
            if (!response.IsSuccessStatusCode) return Results.Problem("Google Places search failed. Check API enablement, key restrictions, billing or rate limits; address entry still works.", statusCode: 503);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var places = new List<PlaceSearchResult>();
            if (doc.RootElement.TryGetProperty("places", out var items))
                foreach (var item in items.EnumerateArray())
                {
                    if (!item.TryGetProperty("location", out var location) || !item.TryGetProperty("formattedAddress", out var address) ||
                        !item.TryGetProperty("displayName", out var name) || !name.TryGetProperty("text", out var text)) continue;
                    string attribution = item.TryGetProperty("attributions", out var attrs) ? string.Join("; ", attrs.EnumerateArray().Select(a =>
                        (a.TryGetProperty("provider", out var p) ? p.GetString() : "") +
                        (a.TryGetProperty("providerUri", out var u) ? " " + u.GetString() : ""))) : "";
                    places.Add(new(text.GetString() ?? "Place", address.GetString() ?? "", location.GetProperty("latitude").GetDouble(), location.GetProperty("longitude").GetDouble(), attribution));
                }
            return Results.Ok(places);
        }
        catch (HttpRequestException) { return Results.Problem("Business search provider unavailable.", statusCode: 503); }
        catch (OperationCanceledException) { return Results.Problem("Business search timed out.", statusCode: 503); }
        catch (JsonException) { return Results.Problem("Invalid business search response.", statusCode: 503); }
    }
}
