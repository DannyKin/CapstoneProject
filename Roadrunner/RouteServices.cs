using System.Net.Http.Json;
using System.Text.Json;

namespace Roadrunner;

public class RouteService
{
    private static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(90) };
    private static async Task<T> PostAsync<T>(string endpoint, object body) where T : class
    {
        using var response = await client.PostAsJsonAsync($"{BackendConnection.BaseUrl}/{endpoint}", body);
        if (!response.IsSuccessStatusCode)
        {
            string detail = await response.Content.ReadAsStringAsync();
            try { using var json = JsonDocument.Parse(detail); if (json.RootElement.TryGetProperty("detail", out var d)) detail = d.GetString() ?? detail; }
            catch (JsonException) { }
            catch (InvalidOperationException) { }
            throw new InvalidOperationException($"Request failed ({(int)response.StatusCode}): {detail}");
        }
        var result = await response.Content.ReadFromJsonAsync<T>();
        return result ?? throw new InvalidOperationException("No response was returned.");
    }
    public async Task<RouteResponse> GetRouteAsync(LessonSettings settings, bool replan = false)
    {
        var result = await PostAsync<RouteResponse>(replan ? "replan" : "route", settings);
        if (result.Routes.Count == 0) throw new InvalidOperationException("No feasible route was returned.");
        return result;
    }
    public Task<StopInsertionResult> EvaluateStopAsync(StopInsertionRequest request) =>
        PostAsync<StopInsertionResult>("insert-stop", request);
    public Task<List<PlaceSearchResult>> SearchPlacesAsync(string query, double latitude, double longitude) =>
        PostAsync<List<PlaceSearchResult>>("places/search", new PlacesSearchRequest(query, latitude, longitude));
}
