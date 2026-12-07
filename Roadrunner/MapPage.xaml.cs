using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace Roadrunner;

public partial class MapPage : ContentPage
{
    private double PullUpStarting;
    private readonly LessonSettings Settings;
    private List<RouteResult> routes = new();
    private bool loaded;

    public MapPage(LessonSettings settings)
    {
        InitializeComponent();
        Settings = settings;
        Loaded += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            await LoadRouteAsync();
        };
    }

    private static async Task<Location> ResolveAddress(string address)
    {
        var locations = await Geocoding.Default.GetLocationsAsync(address);
        return locations?.FirstOrDefault() ?? throw new InvalidOperationException($"Address not found: {address}");
    }

    private async Task LoadRouteAsync()
    {
        try
        {
            Route1Title.Text = "Calculating routes…";
            Route1ETA.Text = "Please keep this page open.";
            Location start;
            if (Settings.StartLocationType == "EnteredAddress") start = await ResolveAddress(Settings.StartAddress);
            else
            {
                if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
                    throw new InvalidOperationException("Location permission is required. You can also enter an address.");
                start = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15)))
                    ?? throw new InvalidOperationException("Current location unavailable. Enter an address instead.");
                FullScreenMap.IsShowingUser = true;
            }
            Settings.StartLatitude = start.Latitude;
            Settings.StartLongitude = start.Longitude;
            Location dropOff = Settings.SameAsStart ? start : await ResolveAddress(Settings.DropOffAddress);
            Settings.DropOffLatitude = dropOff.Latitude;
            Settings.DropOffLongitude = dropOff.Longitude;
            if (Settings.DropOffTime.HasValue)
                Settings.LessonEndTime = new DateTimeOffset(DateTime.Today.Add(Settings.DropOffTime.Value));
            if (Settings.SelectedSkills.Contains("Parking"))
            {
                var parking = await ResolveAddress(Settings.ParkingAddress);
                Settings.ParkingPracticeStops = new() { new ParkingPracticeStop { Location = new RouteWaypoint { Latitude = parking.Latitude, Longitude = parking.Longitude, LocationName = Settings.ParkingAddress }, Maneuvers = 4, PracticeMinutes = 10 } };
            }
            FullScreenMap.MoveToRegion(MapSpan.FromCenterAndRadius(start, Distance.FromMiles(2)));
            var response = await new RouteService().GetRouteAsync(Settings);
            routes = response.Routes.Take(3).ToList();
            ShowOptions();
            DrawRoute(0);
            if (response.Warnings.Count > 0)
                await DisplayAlert("Route planning notes", string.Join("\n\n", response.Warnings), "OK");
        }
        catch (Exception ex)
        {
            Route1Title.Text = "Route unavailable";
            Route1ETA.Text = "Return to lesson settings to retry.";
            await DisplayAlert("Routing error", ex.Message, "OK");
        }
    }

    private void ShowOptions()
    {
        var rows = new[] { Row2, Row3, Row4 };
        var titles = new[] { Route1Title, Route2Title, Route3Title };
        var skills = new[] { Route1Skills, Route2Skills, Route3Skills };
        var etas = new[] { Route1ETA, Route2ETA, Route3ETA };
        var status = new[] { Route1HighwayStatus, Route2HighwayStatus, Route3HighwayStatus };
        var warnings = new[] { Route1Warnings, Route2Warnings, Route3Warnings };
        var buttons = new[] { Route1GoBtn, Route2GoBtn, Route3GoBtn };
        for (int i = 0; i < 3; i++)
        {
            rows[i].IsVisible = i < routes.Count;
            buttons[i].IsEnabled = i < routes.Count;
            warnings[i].Children.Clear();
            if (i >= routes.Count) continue;
            var r = routes[i];
            titles[i].Text = $"{i+1}. {r.Name}";
            skills[i].Text = string.Join(" • ", r.SkillProgress.Select(s => $"{s.Skill}: {s.Planned:0.#}/{s.Target:0.#} {s.Unit.ToLowerInvariant()}{(s.IsPlannedOnly ? " (planned)" : "")}"));
            etas[i].Text = $"{r.TotalPlannedSeconds / 60.0:0.#} min • {r.DistanceMeters / 1609.344:0.#} mi";
            status[i].Text = $"{r.SkillProgress.Count(s => s.MinimumMet)}/{r.SkillProgress.Count} skill minimums met (estimated)";
            var missing = r.SkillProgress.Where(s => !s.MinimumMet).Select(s => s.Skill).ToList();
            if (missing.Count > 0) warnings[i].Children.Add(new Label { Text = "Below minimum: " + string.Join(", ", missing), TextColor = Colors.DarkOrange, FontSize = 12 });
        }
    }

    private void DrawRoute(int index)
    {
        if (index < 0 || index >= routes.Count) return;
        try
        {
            var r = routes[index];
            var points = RoutePolylineDecoder.Decode(r.EncodedPolyline);
            if (points.Count == 0) throw new InvalidOperationException("Route has no map geometry.");
            FullScreenMap.MapElements.Clear();
            FullScreenMap.Pins.Clear();
            var line = new Microsoft.Maui.Controls.Maps.Polyline { StrokeColor = Colors.DodgerBlue, StrokeWidth = 6 };
            foreach (var point in points) line.Geopath.Add(point);
            FullScreenMap.MapElements.Add(line);
            foreach (var p in r.Waypoints)
                FullScreenMap.Pins.Add(new Pin { Label = string.IsNullOrWhiteSpace(p.LocationName) ? "Practice stop" : p.LocationName, Location = new Location(p.Latitude, p.Longitude) });
            double south = points.Min(p => p.Latitude), north = points.Max(p => p.Latitude);
            double west = points.Min(p => p.Longitude), east = points.Max(p => p.Longitude);
            FullScreenMap.MoveToRegion(new MapSpan(new Location((south+north)/2, (west+east)/2), Math.Max(0.01,(north-south)*1.3), Math.Max(0.01,(east-west)*1.3)));
            var buttons = new[] { Route1GoBtn, Route2GoBtn, Route3GoBtn };
            for (int i = 0; i < buttons.Length; i++) buttons[i].Text = i == index ? "VIEWING" : "VIEW";
        }
        catch (Exception ex) { Route1ETA.Text = "Map error: " + ex.Message; }
    }
    private void OnRoute1Go(object sender, EventArgs e) => DrawRoute(0);
    private void OnRoute2Go(object sender, EventArgs e) => DrawRoute(1);
    private void OnRoute3Go(object sender, EventArgs e) => DrawRoute(2);

    private async void OnPullUpSheetPanUpdated(object sender, PanUpdatedEventArgs e)
    {
        if (e.StatusType == GestureStatus.Started) PullUpStarting = PullUpSheetGrid.TranslationY;
        else if (e.StatusType == GestureStatus.Running) PullUpSheetGrid.TranslationY = Math.Clamp(PullUpStarting + e.TotalY, -150, 300);
        else if (e.StatusType == GestureStatus.Completed)
            await PullUpSheetGrid.TranslateTo(0, PullUpSheetGrid.TranslationY < 100 ? 0 : 240, 200, Easing.CubicOut);
    }
}
