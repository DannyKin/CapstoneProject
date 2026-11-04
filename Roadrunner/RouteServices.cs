namespace Roadrunner;

public class RouteServices 
{
    public async Task<RouteResult> GetRouteAsync(LessonSettings settings)
    {
        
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
            //backend
            string url = "http://localhost:5092/route";

            // Send the instructor's lesson settings to the backend.
            HttpResponseMessage response =
                await client.PostAsJsonAsync(url, settings);

            // Check whether the server accepted the request.
            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"Route request failed: {response.StatusCode}");
            }

            // Convert the JSON response into a RouteResult object.
            RouteResult? route =
                await response.Content.ReadFromJsonAsync<RouteResult>();

            if (route == null)
            {
                throw new Exception("The server returned an empty route.");
            }

            return route;
            }
            catch (HttpRequestException)
            {
                throw new Exception(
                    "Unable to connect to the routing server. Check your internet connection.");
            }
            catch (TaskCanceledException)
            {
                throw new Exception("The route request timed out.");
            }
    }
}
