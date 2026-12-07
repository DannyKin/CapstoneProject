using System.Net.Http.Json;
using System.Text.Json;

namespace Roadrunner;

public class RouteService
{
    private static readonly HttpClient client = new() { Timeout = TimeSpan.FromSeconds(90) };
    public async Task<RouteResponse> GetRouteAsync(LessonSettings settings, bool replan = false)
    {
        // Local Mac/iOS simulator development. Android emulator uses its host alias.
        string host = DeviceInfo.Platform == DevicePlatform.Android ? "10.0.2.2" : "localhost";
        string endpoint = replan ? "replan" : "route";
        using var response = await client.PostAsJsonAsync($"http://{host}:5092/{endpoint}", settings);
        if (!response.IsSuccessStatusCode)
        {
            string detail = await response.Content.ReadAsStringAsync();
            try { using var json = JsonDocument.Parse(detail); if (json.RootElement.TryGetProperty("detail", out var d)) detail = d.GetString() ?? detail; }
            catch (JsonException) { }
            throw new InvalidOperationException($"Routing error ({(int)response.StatusCode}): {detail}");
        }
        var result = await response.Content.ReadFromJsonAsync<RouteResponse>();
        if (result == null || result.Routes.Count == 0) throw new InvalidOperationException("No feasible route was returned.");
        return result;
    }
}
