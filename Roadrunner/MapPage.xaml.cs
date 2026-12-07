using Microsoft.Maui.Dispatching;

using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace Roadrunner;

public partial class MapPage : ContentPage
{
    double PullUpStarting = 0;
    private int SelectedRoute;
    private bool routeAvailable;
    private bool routeLoading;
    private LessonSettings Settings;
    private List<RouteResult> routes = new();
    private int previewIndex = 0;
    private bool loaded;

    public MapPage(LessonSettings settings)
    {
        InitializeComponent();

        Settings = settings;

        AddStopBtn.IsEnabled = false;
        NavigationAddStopBtn.IsEnabled = false;
        Route1GoBtn.IsEnabled = false;
        Route2GoBtn.IsEnabled = false;
        Route3GoBtn.IsEnabled = false;

        Route1ETA.Text = "Calculating route...";
        Route2ETA.Text = "Not available";
        Route3ETA.Text = "Not available";

        Loaded += async (s, e) =>
        {
            if (loaded) return;
            loaded = true;
            if (Settings.StartLocationType == "EnteredAddress")
            {
                await CenterMapOnEnteredAddress();
            }
            else
            {
                await CenterMapOnCurrentLocation();
            }
        };
    }

    private async Task CenterMapOnCurrentLocation()
    {
        if (Settings.StartLocationType == "CurrentLocation")
        {
            var selectedLocation = new Location(
                Settings.StartLatitude,
                Settings.StartLongitude);

            var selectedMapSpan = MapSpan.FromCenterAndRadius(
                selectedLocation,
                Distance.FromMiles(2));

            FullScreenMap.MoveToRegion(selectedMapSpan);

            await LoadRouteAsync();
            return;
        }

        var permission =
            await Permissions.RequestAsync<Permissions.LocationWhenInUse>();

        if (permission != PermissionStatus.Granted)
        {
            await DisplayAlert(
                "Location Permission",
                "Location permission is required to use your current location.",
                "OK");
            return;
        }

        try
        {
            var location =
                await Geolocation.Default.GetLocationAsync();

            if (location == null)
            {
                await DisplayAlert(
                    "Location Error",
                    "Unable to determine your current location.",
                    "OK");
                return;
            }

            Settings.StartLatitude = location.Latitude;
            Settings.StartLongitude = location.Longitude;

            var mapSpan = MapSpan.FromCenterAndRadius(
                new Location(location.Latitude, location.Longitude),
                Distance.FromMiles(2));

            FullScreenMap.MoveToRegion(mapSpan);

            await LoadRouteAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Location Error",
                ex.Message,
                "OK");
        }
    }

    private async Task CenterMapOnEnteredAddress()
    {
        try
        {
            var locations =
                await Geocoding.Default.GetLocationsAsync(
                    Settings.StartAddress);

            var location = locations?.FirstOrDefault();

            if (location == null)
            {
                await DisplayAlert(
                    "Address Not Found",
                    "Please enter a valid starting address.",
                    "OK");
                return;
            }

            Settings.StartLatitude = location.Latitude;
            Settings.StartLongitude = location.Longitude;

            var mapSpan = MapSpan.FromCenterAndRadius(
                new Location(location.Latitude, location.Longitude),
                Distance.FromMiles(2));

            FullScreenMap.MoveToRegion(mapSpan);

            await LoadRouteAsync();
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Location Error",
                ex.Message,
                "OK");
        }
    }



    private async void OnRetryRoute(
        object? sender, EventArgs e)
    {
        if (routeLoading)
            return;

        await LoadRouteAsync();
    }

    private async Task<bool> LoadRouteAsync(LessonSettings? request = null, bool replan = false)
    {
        if (routeLoading) return false;
        routeLoading = true;
        bool hadRoute = routeAvailable;
        request ??= Settings;
        RetryRouteBtn.IsVisible = false;
        RetryRouteBtn.IsEnabled = false;
        Route1GoBtn.IsEnabled = Route2GoBtn.IsEnabled = Route3GoBtn.IsEnabled = false;
        AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = false;
        Route1ETA.Text = "Calculating routes...";
        try
        {
            if (!replan)
            {
                Location start = new(request.StartLatitude, request.StartLongitude);
                Location dropOff = request.SameAsStart ? start : await ResolveAddress(request.DropOffAddress);
                request.DropOffLatitude = dropOff.Latitude;
                request.DropOffLongitude = dropOff.Longitude;
                if (request.DropOffTime.HasValue)
                    request.LessonEndTime = new DateTimeOffset(DateTime.Today.Add(request.DropOffTime.Value));
                if (request.SelectedSkills.Contains("Parking") && request.ParkingPracticeStops.Count == 0)
                {
                    var parking = await ResolveAddress(request.ParkingAddress);
                    request.ParkingPracticeStops.Add(new ParkingPracticeStop
                    {
                        Location = new RouteWaypoint { Latitude = parking.Latitude, Longitude = parking.Longitude, LocationName = request.ParkingAddress },
                        Maneuvers = 4, PracticeMinutes = 10
                    });
                }
            }
            var response = await new RouteService().GetRouteAsync(request, replan);
            var nextRoutes = response.Routes.Take(3).ToList();
            if (nextRoutes.Count == 0 || RoutePolylineDecoder.Decode(nextRoutes[0].EncodedPolyline).Count == 0)
                throw new InvalidOperationException("No usable route geometry was returned.");
            routes = nextRoutes;
            Settings = request;
            previewIndex = 0;
            routeAvailable = true;
            ShowOptions();
            DrawRoute(0);
            if (replan) SelectedRoute = 1;
            if (response.Warnings.Count > 0)
                await DisplayAlert("Route planning notes", string.Join("\n\n", response.Warnings), "OK");
            return true;
        }
        catch (Exception ex)
        {
            routeAvailable = hadRoute;
            if (hadRoute) ShowOptions();
            else Route1ETA.Text = "Route unavailable";
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlert("Route Unavailable", ex.Message, "OK");
            return false;
        }
        finally
        {
            routeLoading = false;
            Route1GoBtn.IsEnabled = routeAvailable && routes.Count > 0;
            Route2GoBtn.IsEnabled = routeAvailable && routes.Count > 1;
            Route3GoBtn.IsEnabled = routeAvailable && routes.Count > 2;
            Route1GoBtn.IsVisible = routeAvailable;
            RetryRouteBtn.IsVisible = RetryRouteBtn.IsEnabled = !routeAvailable;
            AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = routeAvailable;
        }
    }

    private static async Task<Location> ResolveAddress(string address)
    {
        var locations = await Geocoding.Default.GetLocationsAsync(address);
        return locations?.FirstOrDefault() ?? throw new InvalidOperationException($"Address not found: {address}");
    }

    private async void OnPullUpSheetPanUpdated(
        object sender,
        PanUpdatedEventArgs e)
    {
        if (e.StatusType == GestureStatus.Started)
        {
            PullUpStarting = PullUpSheetGrid.TranslationY;
        }
        else if (e.StatusType == GestureStatus.Running)
        {
            PullUpSheetGrid.TranslationY = Math.Clamp(
                PullUpStarting + e.TotalY,
                -150,
                500);
        }
        else if (e.StatusType == GestureStatus.Completed)
        {
            double CurrentPosition = PullUpSheetGrid.TranslationY;

            if (CurrentPosition < -100)
            {
                await PullUpSheetGrid.TranslateTo(
                    0, -150, 200, Easing.CubicOut);
            }
            else if (CurrentPosition < 200)
            {
                await PullUpSheetGrid.TranslateTo(
                    0, 100, 200, Easing.CubicOut);
            }
            else
            {
                await PullUpSheetGrid.TranslateTo(
                    0, 500, 200, Easing.CubicOut);
            }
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
            buttons[i].Text = i == previewIndex ? "GO" : "VIEW";
            warnings[i].Children.Clear();
            if (i >= routes.Count) continue;
            var r = routes[i];
            titles[i].Text = $"{i+1}. {r.Name}";
            skills[i].Text = string.Join(" • ", r.SkillProgress.Select(s => $"{s.Skill}: {s.Completed + s.Planned:0.#}/{s.Target:0.#} {s.Unit.ToLowerInvariant()}{(s.IsPlannedOnly ? " (planned)" : "")}"));
            etas[i].Text = $"{r.TotalPlannedSeconds / 60.0:0.#} min • {r.DistanceMeters / 1609.344:0.#} mi";
            status[i].Text = $"{r.SkillProgress.Count(s => s.MinimumMet)}/{r.SkillProgress.Count} skill minimums met (estimated)";
            var missing = r.SkillProgress.Where(s => !s.MinimumMet).Select(s => s.Skill).ToList();
            if (missing.Count > 0) warnings[i].Children.Add(new Label { Text = "Below minimum: " + string.Join(", ", missing), TextColor = Colors.DarkOrange, FontSize = 12 });
        }
    }

    private bool DrawRoute(int index)
    {
        if (index < 0 || index >= routes.Count) return false;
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
            for (int i = 0; i < buttons.Length; i++) buttons[i].Text = i == index ? "GO" : "VIEW";
            return true;
        }
        catch (Exception ex) { Route1ETA.Text = "Map error: " + ex.Message; return false; }
    }
    private void OnRoute1Go(object sender, EventArgs e) => SelectOrStart(0);
    private void OnRoute2Go(object sender, EventArgs e) => SelectOrStart(1);
    private void OnRoute3Go(object sender, EventArgs e) => SelectOrStart(2);

    private void SelectOrStart(int index)
    {
        if (!routeAvailable || routeLoading || index >= routes.Count) return;
        if (!DrawRoute(index)) return;
        if (previewIndex != index)
        {
            previewIndex = index;
            return;
        }
        SelectedRoute = index + 1;
        PullUpSheetGrid.IsVisible = false;
        ActiveNavigationPage.IsVisible = true;
        StartLessonTimer();
    }

    private async void OnAddStop(object? sender, EventArgs e)
    {
        if (routeLoading || !routeAvailable) return;
        string? address = await DisplayPromptAsync("Add Stop", "Enter the additional stop address.", "Continue", "Cancel", placeholder: "Street address, city, state");
        if (string.IsNullOrWhiteSpace(address)) return;
        address = address.Trim();
        if (Settings.AdditionalStops.Any(x => string.Equals(x, address, StringComparison.OrdinalIgnoreCase)))
        {
            await DisplayAlert("Duplicate Stop", "This stop has already been added.", "OK");
            return;
        }
        string? mode = await DisplayActionSheet("Stop priority", "Cancel", null, "Urgent (next stop)", "Along route");
        if (mode != "Urgent (next stop)" && mode != "Along route") return;
        try
        {
            var location = await ResolveAddress(address);
            // Copy the request so a failed replan cannot change the working lesson.
            var request = System.Text.Json.JsonSerializer.Deserialize<LessonSettings>(System.Text.Json.JsonSerializer.Serialize(Settings))!;
            bool active = lessonTimerStarted;
            if (active)
            {
                if (DateTime.Now >= lessonDeadline)
                {
                    await DisplayAlert("Lesson ended", "The lesson deadline has passed.", "OK");
                    return;
                }
                // Replanning is from the actual current position and original drop-off.
                if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
                    throw new InvalidOperationException("Current location permission is required to replan.");
                var current = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15)))
                    ?? throw new InvalidOperationException("Current location unavailable.");
                request.StartLatitude = current.Latitude;
                request.StartLongitude = current.Longitude;
                request.StartAddress = "";
                request.SameAsStart = false;
                request.LessonEndTime = new DateTimeOffset(lessonDeadline);
                request.RouteOptions = 1;
                // Ask rather than automatically crediting planned practice or assuming stops were visited.
                bool confirm = await DisplayAlert("Update lesson progress", "Enter total completed practice for each selected skill and confirm which stops are still pending. Park safely before continuing.", "Continue", "Cancel");
                if (!confirm) return;
                foreach (var skill in request.SelectedSkills)
                {
                    string unit = skill == "Parking" ? "maneuvers" : skill == "Roundabouts" ? "roundabouts" : skill == "OneWays" ? "left turns" : "minutes";
                    string? value = await DisplayPromptAsync("Completed practice", $"Total completed {skill} ({unit})", "Save", "Cancel", keyboard: Keyboard.Numeric, initialValue: request.CompletedPractice.GetValueOrDefault(skill).ToString(System.Globalization.CultureInfo.CurrentCulture));
                    if (value == null) return;
                    if (!double.TryParse(value, out double completed) || !double.IsFinite(completed) || completed < 0 || (unit != "minutes" && completed != Math.Floor(completed)))
                    {
                        await DisplayAlert("Invalid practice", "Enter a nonnegative amount (whole numbers for maneuvers).", "OK");
                        return;
                    }
                    request.CompletedPractice[skill] = completed;
                }
                if (request.UrgentStop != null && !await DisplayAlert("Previous stop", $"Still need to visit {request.UrgentStop.LocationName}?", "Keep", "Already visited / remove")) request.UrgentStop = null;
                foreach (var stop in request.AlongRouteStops.ToList())
                    if (!await DisplayAlert("Previous stop", $"Still need to visit {stop.LocationName}?", "Keep", "Already visited / remove")) request.AlongRouteStops.Remove(stop);
                foreach (var parking in request.ParkingPracticeStops.ToList())
                    if (!await DisplayAlert("Parking practice", $"Still need the planned parking stop at {parking.Location.LocationName}?", "Keep", "Already done / remove")) request.ParkingPracticeStops.Remove(parking);
                request.AdditionalStops = request.AlongRouteStops.Select(x => x.LocationName).ToList();
                if (request.UrgentStop != null) request.AdditionalStops.Add(request.UrgentStop.LocationName);
            }
            var waypoint = new RouteWaypoint { Latitude = location.Latitude, Longitude = location.Longitude, LocationName = address };
            if (mode == "Urgent (next stop)")
            {
                if (request.UrgentStop != null) request.AlongRouteStops.Add(request.UrgentStop);
                request.UrgentStop = waypoint;
            }
            else request.AlongRouteStops.Add(waypoint);
            request.AdditionalStops.Add(address);
            if (await LoadRouteAsync(request, active))
                await DisplayAlert("Stop Added", "The stop has been added and the route updated.", "OK");
            else
                await DisplayAlert("Stop Not Added", "Your previous route has been preserved. Try again when routing is available.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Stop Not Added", ex.Message, "OK");
        }
    }

    private void OnLessonDrawerTapped(
        object? sender, TappedEventArgs e)
    {
        LessonDrawerControls.IsVisible =
            !LessonDrawerControls.IsVisible;
    }

    private void OnLessonDrawerSwiped(
        object? sender, SwipedEventArgs e)
    {
        LessonDrawerControls.IsVisible =
            e.Direction == SwipeDirection.Up;
    }


    private readonly List<string> evaluationNotes = new();

    private async void OnAddEvaluationNote(
        object? sender, EventArgs e)
    {
        string? note = await DisplayPromptAsync(
            "Student Evaluation",
            "Enter an observation about the student's driving.",
            "Save Note",
            "Cancel",
            placeholder: "Enter evaluation note",
            maxLength: 500);

        if (note == null)
            return;

        if (string.IsNullOrWhiteSpace(note))
        {
            await DisplayAlert(
                "Missing Note",
                "Please enter an evaluation note.",
                "OK");
            return;
        }

        evaluationNotes.Add(
            $"{DateTime.Now:h:mm tt} - {note.Trim()}");

        await DisplayAlert(
            "Note Saved",
            $"Evaluation note saved. Total notes: {evaluationNotes.Count}",
            "OK");
    }


    private async void OnEndRoute(
        object? sender, EventArgs e)
    {
        bool confirmed = await DisplayAlert(
            "End Lesson",
            "Are you sure you want to end this driving lesson?",
            "End Lesson",
            "Continue Lesson");

        if (!confirmed)
            return;

        StopLessonTimer();

        string summary = evaluationNotes.Count == 0
            ? "No evaluation notes were recorded."
            : string.Join("\n\n", evaluationNotes);

        await DisplayAlert(
            "Student Evaluation Summary",
            $"Lesson completed.\n\nTotal notes: {evaluationNotes.Count}\n\n{summary}",
            "Finish");

        evaluationNotes.Clear();

        await Navigation.PopAsync();
    }


    private IDispatcherTimer? lessonTimer;
    private DateTime lessonDeadline;
    private bool lessonTimerStarted;
    private bool expirationNotified;

    private void StartLessonTimer()
    {
        if (lessonTimerStarted)
            return;

        lessonTimerStarted = true;
        expirationNotified = false;

        if (Settings.DropOffTime.HasValue)
        {
            lessonDeadline = DateTime.Today
                .Add(Settings.DropOffTime.Value);
        }
        else
        {
            lessonDeadline = DateTime.Now.AddMinutes(
                Settings.DurationMinutes ?? 60);
        }

        Settings.LessonEndTime = new DateTimeOffset(lessonDeadline);
        LessonEndTime.Text = lessonDeadline.ToString("h:mm tt");

        lessonTimer = Dispatcher.CreateTimer();
        lessonTimer.Interval = TimeSpan.FromSeconds(1);
        lessonTimer.Tick += OnLessonTimerTick;
        lessonTimer.Start();

        OnLessonTimerTick(this, EventArgs.Empty);
    }

    private async void OnLessonTimerTick(
        object? sender, EventArgs e)
    {
        TimeSpan remaining =
            lessonDeadline - DateTime.Now;

        int minutes = Math.Max(
            0, (int)Math.Ceiling(remaining.TotalMinutes));

        LessonMinutesLeft.Text = minutes.ToString();

        if (remaining <= TimeSpan.Zero &&
            !expirationNotified)
        {
            expirationNotified = true;
            StopLessonTimer();

            await DisplayAlert(
                "Lesson Time Complete",
                "The scheduled lesson time has ended.",
                "OK");
        }
    }

    private void StopLessonTimer()
    {
        if (lessonTimer != null)
        {
            lessonTimer.Stop();
            lessonTimer.Tick -= OnLessonTimerTick;
            lessonTimer = null;
        }
    }

    protected override void OnDisappearing()
    {
        StopLessonTimer();
        base.OnDisappearing();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (lessonTimerStarted &&
            !expirationNotified &&
            lessonTimer == null)
        {
            lessonTimer = Dispatcher.CreateTimer();
            lessonTimer.Interval = TimeSpan.FromSeconds(1);
            lessonTimer.Tick += OnLessonTimerTick;
            lessonTimer.Start();

            OnLessonTimerTick(this, EventArgs.Empty);
        }
    }

}
