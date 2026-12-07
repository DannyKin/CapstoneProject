using System.Text.Json;

namespace Roadrunner;

public partial class MapPage
{
    private RouteResult? previewMapRoute, activeMapRoute;
    private bool previewMapReady, activeMapReady, mapPositionBusy;
    private static string GoogleMapUrl => BackendConnection.BaseUrl + "/map";
    private bool followPosition = true;
    private (double Lat, double Lon)? lastMapPosition;

    private void UpdateGoogleMapRoute(RouteResult route, bool active)
    {
        var view = active ? ActiveGoogleMap : PreviewGoogleMap;
        if (active) activeMapRoute = route; else previewMapRoute = route;
        if (view.Source == null) { view.Source = new UrlWebViewSource { Url = GoogleMapUrl }; return; }
        if (active ? activeMapReady : previewMapReady) _ = RenderGoogleMapRouteAsync(view, route);
    }

    private async void OnGoogleMapNavigated(object sender, WebNavigatedEventArgs e)
    {
        if (sender is not WebView view || e.Result != WebNavigationResult.Success) return;
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) || !Uri.TryCreate(GoogleMapUrl, UriKind.Absolute, out var expected) || uri != expected) return;
        bool active = ReferenceEquals(view, ActiveGoogleMap);
        if (active) activeMapReady = true; else previewMapReady = true;
        var route = active ? activeMapRoute : previewMapRoute;
        if (route != null) await RenderGoogleMapRouteAsync(view, route);
        if (active && lastMapPosition is { } position) UpdateGoogleMapPosition(position.Lat, position.Lon);
    }

    private async Task RenderGoogleMapRouteAsync(WebView view, RouteResult route)
    {
        try
        {
            var data = new
            {
                path = RoutePolylineDecoder.Decode(route.EncodedPolyline).Select(p => new { lat = p.Latitude, lng = p.Longitude }),
                stops = route.Waypoints.Select(p => new { lat = p.Latitude, lng = p.Longitude, name = p.LocationName })
            };
            await view.EvaluateJavaScriptAsync("window.setRoadrunnerRoute(" + JsonSerializer.Serialize(data) + ")");
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Map rendering: " + ex.Message); }
    }

    private async void UpdateGoogleMapPosition(double latitude, double longitude)
    {
        lastMapPosition = (latitude, longitude);
        if (!activeMapReady || mapPositionBusy) return;
        mapPositionBusy = true;
        try
        {
            string point = JsonSerializer.Serialize(new { lat = latitude, lng = longitude, follow = followPosition });
            await ActiveGoogleMap.EvaluateJavaScriptAsync("window.setRoadrunnerPosition(" + point + ")");
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Map position: " + ex.Message); }
        finally { mapPositionBusy = false; }
    }
    private async void OnFollowRoute(object sender, EventArgs e)
    {
        followPosition = true;
        if (activeMapReady)
        {
            try { await ActiveGoogleMap.EvaluateJavaScriptAsync("window.setRoadrunnerFollow(true)"); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
        if (lastMapPosition is { } position) UpdateGoogleMapPosition(position.Lat, position.Lon);
    }

    private async void OnWholeRoute(object sender, EventArgs e)
    {
        followPosition = false;
        if (!activeMapReady) return;
        try { await ActiveGoogleMap.EvaluateJavaScriptAsync("window.setRoadrunnerFollow(false); window.showRoadrunnerWholeRoute()"); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }
}
