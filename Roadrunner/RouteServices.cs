
using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace Roadrunner;

public class RouteService
{
    private static readonly HttpClient client = new HttpClient();

    public async Task<RouteResult> GetRouteAsync(LessonSettings settings)
    {
        try
        {
            string url = "http://localhost:5092/route";

            HttpResponseMessage response =
                await client.PostAsJsonAsync(url, settings);

            if (!response.IsSuccessStatusCode)
            {
                string errorMessage =
                    await response.Content.ReadAsStringAsync();

                throw new Exception(
                    $"Route request failed: {response.StatusCode}\n{errorMessage}");
            }

            RouteResult? route =
                await response.Content.ReadFromJsonAsync<RouteResult>();

            if (route == null)
            {
                throw new Exception("The server returned an empty route.");
            }

            return route;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception(
                "Unable to connect to the routing server.", ex);
        }
        catch (TaskCanceledException ex)
        {
            throw new Exception(
                "The routing request timed out.", ex);
        }
    }
}
