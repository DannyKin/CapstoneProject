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
        if (routeLoading || stopEditing)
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
        AvoidHighwayControl.IsEnabled = false;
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
            ApplyRouteResponse(request, response.Routes, replan);
            foreach (string warning in response.Warnings)
                System.Diagnostics.Debug.WriteLine("Route planning: " + warning);
            if (!replan && routes.Count < request.RouteOptions)
                Route1Warnings.Children.Add(new Label { Text = "Fewer route options available within the lesson time and search limits.", FontSize = 12, TextColor = Colors.DarkOrange });
            return true;
        }
        catch (Exception ex)
        {
            routeAvailable = hadRoute;
            if (hadRoute) ShowOptions();
            else Route1ETA.Text = "Route unavailable";
            System.Diagnostics.Debug.WriteLine(ex);
            await DisplayAlert(hadRoute ? "Route unchanged" : "Route Unavailable", ex.Message, "OK");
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
            AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = routeAvailable && !stopEditing;
            AvoidHighwayControl.IsEnabled = !lessonTimerStarted && !stopEditing;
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
            UpdateGoogleMapRoute(routes[index], ActiveNavigationPage.IsVisible);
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
        if (!routeAvailable || routeLoading || stopEditing || index >= routes.Count) return;
        if (!DrawRoute(index)) return;
        if (previewIndex != index)
        {
            previewIndex = index;
            return;
        }
        SelectedRoute = index + 1;
        PullUpSheetGrid.IsVisible = false;
        ActiveNavigationPage.IsVisible = true;
        PreviewGoogleMap.IsVisible = false;
        AvoidHighwayControl.IsEnabled = false;
        StartLessonTimer();
        StartNavigationPreview(routes[index]);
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

        try
        {
            var database = new RoadrunnerDatabase();

            await database.SaveLessonEvaluation(
                new LessonEvaluation
                {
                    CompletedAt = DateTime.Now,
                    DurationMinutes = Settings.DurationMinutes ?? 60,
                    Skills = string.Join(", ", Settings.SelectedSkills),
                    Notes = string.Join("\n\n", evaluationNotes),
                    NoteCount = evaluationNotes.Count
                });
        }
        catch (Exception)
        {
            await DisplayAlert(
                "Save Failed",
                "Unable to save the evaluation. Your notes have been retained. Please try again.",
                "OK");
            return;
        }

        StopNavigationPreview();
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
            StopNavigationPreview();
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
        StopNavigationPreview();
        StopLessonTimer();
        lastNavigationLeg = null;
        base.OnDisappearing();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (!lessonTimerStarted || expirationNotified || lessonTimer != null) return;
        if (DateTime.Now >= lessonDeadline) { OnLessonTimerTick(this, EventArgs.Empty); return; }
        if (!navigationArrived && navigationTimer == null)
            DirectionFollowing.Text = "Navigation paused after leaving screen; replan from current location while parked.";
        lessonTimer = Dispatcher.CreateTimer();
        lessonTimer.Interval = TimeSpan.FromSeconds(1);
        lessonTimer.Tick += OnLessonTimerTick;
        lessonTimer.Start();
        OnLessonTimerTick(this, EventArgs.Empty);
    }
}
