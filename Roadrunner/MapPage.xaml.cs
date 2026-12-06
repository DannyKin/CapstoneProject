using Microsoft.Maui.Dispatching;

using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace Roadrunner;

public partial class MapPage : ContentPage
{
    double PullUpStarting = 0;
    private int SelectedRoute;
    private LessonSettings Settings;

    public MapPage(LessonSettings settings)
    {
        InitializeComponent();

        Settings = settings;

        Loaded += async (s, e) =>
        {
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

    private async Task LoadRouteAsync()
    {


        try
        {
            Route1ETA.Text = "Calculating route...";

            RouteService routeService = new RouteService();

            RouteResult route =
                await routeService.GetRouteAsync(Settings);

            double miles = route.DistanceMeters / 1609.344;

            int minutes =
                (int)Math.Ceiling(route.DurationSeconds / 60.0);

            Route1ETA.Text =
                $"{minutes} min • {miles:F1} miles";
        }
        catch (Exception ex)
        {
            Route1ETA.Text = "Route unavailable";

            await DisplayAlert(
                "Routing Error",
                ex.Message,
                "OK");
        }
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

    private void OnRoute1Go(object sender, EventArgs e)
    {
        SelectedRoute = 1;
        PullUpSheetGrid.IsVisible = false;
        ActiveNavigationPage.IsVisible = true;
        StartLessonTimer();
    }

    private void OnRoute2Go(object sender, EventArgs e)
    {
        SelectedRoute = 2;
        PullUpSheetGrid.IsVisible = false;
        ActiveNavigationPage.IsVisible = true;
        StartLessonTimer();
    }

    private void OnRoute3Go(object sender, EventArgs e)
    {
        SelectedRoute = 3;
        PullUpSheetGrid.IsVisible = false;
        ActiveNavigationPage.IsVisible = true;
        StartLessonTimer();
    }

    private async void OnAddStop(object? sender, EventArgs e)
    {
        string? address = await DisplayPromptAsync(
            "Add Stop",
            "Enter the address of the additional stop.",
            "Add",
            "Cancel",
            placeholder: "Street address, city, state");

        if (address == null)
            return;

        address = address.Trim();

        if (string.IsNullOrWhiteSpace(address))
        {
            await DisplayAlert(
                "Missing Address",
                "Please enter a stop address.",
                "OK");
            return;
        }

        if (Settings.AdditionalStops.Any(stop =>
            string.Equals(stop, address,
                StringComparison.OrdinalIgnoreCase)))
        {
            await DisplayAlert(
                "Duplicate Stop",
                "This stop has already been added.",
                "OK");
            return;
        }

        try
        {
            var locations = await Geocoding.Default
                .GetLocationsAsync(address);

            var location = locations?.FirstOrDefault();

            if (location == null)
            {
                await DisplayAlert(
                    "Invalid Address",
                    "Please enter a valid stop address.",
                    "OK");
                return;
            }

            Settings.AdditionalStops.Add(address);

            FullScreenMap.Pins.Add(new Pin
            {
                Label = $"Stop {Settings.AdditionalStops.Count}",
                Address = address,
                Location = location,
                Type = PinType.Place
            });

            await DisplayAlert(
                "Stop Added",
                "The stop has been added to your lesson.",
                "OK");

            await LoadRouteAsync();
        }
        catch (Exception)
        {
            await DisplayAlert(
                "Address Verification Failed",
                "Check the address and your internet connection.",
                "OK");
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

        LessonEndTime.Text =
            lessonDeadline.ToString("h:mm tt");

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
