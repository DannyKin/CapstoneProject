using System.Text.Json;

namespace Roadrunner;

public partial class MapPage
{
    private bool stopEditing;
    private bool restoringAvoidToggle;
    private int? lastNavigationLeg;
    private bool navigationArrived;
    private static bool SameWaypoint(RouteWaypoint a, RouteWaypoint b) =>
        Math.Abs(a.Latitude - b.Latitude) < .000001 && Math.Abs(a.Longitude - b.Longitude) < .000001;

    // Validate before replacing the visible lesson. All candidate requests are copies.
    private void ApplyRouteResponse(LessonSettings request, IEnumerable<RouteResult> results, bool active)
    {
        var nextRoutes = results.Take(3).ToList();
        if (nextRoutes.Count == 0 || RoutePolylineDecoder.Decode(nextRoutes[0].EncodedPolyline).Count < 2)
            throw new InvalidOperationException("No usable route geometry was returned.");
        if (active)
        {
            if (!FitsCurrentDeadline(nextRoutes[0], request)) throw new InvalidOperationException("The new route no longer fits the remaining lesson time.");
            _ = NavigationRouteAdapter.Create(nextRoutes[0]);
        }
        routes = nextRoutes;
        Settings = request;
        previewIndex = 0;
        routeAvailable = true;
        ShowOptions();
        SetAvoidToggle(request.AvoidHighways);
        if (active) { SelectedRoute = 1; StartNavigationPreview(routes[0]); }
        else DrawRoute(0);
    }

    private void SetAvoidToggle(bool value)
    {
        restoringAvoidToggle = true;
        try { AvoidHighwayControl.IsToggled = value; }
        finally { restoringAvoidToggle = false; }
    }

    private async void OnAvoidHighwaysToggled(object? sender, ToggledEventArgs e)
    {
        if (restoringAvoidToggle || Settings == null || e.Value == Settings.AvoidHighways) return;
        if (routeLoading || stopEditing || lessonTimerStarted) { SetAvoidToggle(Settings.AvoidHighways); return; }
        if (e.Value && Settings.SelectedSkills.Any(s => s is "Highway" or "Freeway"))
        {
            SetAvoidToggle(Settings.AvoidHighways);
            await DisplayAlert("Conflicting preferences", "Highway or Freeway practice is selected. Change lesson skills first.", "OK");
            return;
        }
        if (!routeAvailable) { Settings.AvoidHighways = e.Value; return; }
        stopEditing = true;
        AvoidHighwayControl.IsEnabled = false;
        AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = false;
        try
        {
            bool confirmed = await DisplayAlert("Recalculate routes?", "Changing this preference recalculates the route. Google may still use highways when necessary.", "Recalculate", "Cancel");
            if (!confirmed) return;
            var request = JsonSerializer.Deserialize<LessonSettings>(JsonSerializer.Serialize(Settings))!;
            request.AvoidHighways = e.Value;
            await LoadRouteAsync(request);
        }
        finally
        {
            SetAvoidToggle(Settings.AvoidHighways);
            AvoidHighwayControl.IsEnabled = true;
            stopEditing = false;
            AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = routeAvailable && !routeLoading;
        }
    }

    private async Task<Location> CurrentStopOriginAsync(bool active)
    {
        if (!active) return new Location(Settings.StartLatitude, Settings.StartLongitude);
        // Simulation must replan from its simulated marker, not the simulator's fixed OS location.
        if (IsSimulation)
        {
            if (lastMapPosition is { } position) return new Location(position.Lat, position.Lon);
            throw new InvalidOperationException("Wait until the simulation has a position before adding a stop.");
        }
        if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            throw new InvalidOperationException("Current location permission is required to replan.");
        var fix = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(15)));
        if (fix == null || fix.Accuracy is null || fix.Accuracy < 0 || fix.Accuracy > 35 || DateTimeOffset.UtcNow - fix.Timestamp > TimeSpan.FromSeconds(15))
            throw new InvalidOperationException("A reliable current location is required. Park safely and retry.");
        return fix;
    }

    private async Task<RouteWaypoint?> ChooseStopAsync(Location origin)
    {
        string? kind = await DisplayActionSheet("Add Stop — park safely first", "Cancel", null, "Street address", "Business or category");
        if (kind == "Street address")
        {
            string? address = await DisplayPromptAsync("Add Stop", "Enter the destination address.", "Continue", "Cancel", placeholder: "Street address, city, state");
            if (string.IsNullOrWhiteSpace(address)) return null;
            var location = await ResolveAddress(address.Trim());
            return new RouteWaypoint { Latitude = location.Latitude, Longitude = location.Longitude, LocationName = address.Trim() };
        }
        if (kind != "Business or category") return null;
        string? query = await DisplayPromptAsync("Business search · Google Maps", "Enter a business name or category. Results are biased toward the current location.", "Search", "Cancel", placeholder: "Kwik Trip, gas station, restroom, food");
        if (string.IsNullOrWhiteSpace(query)) return null;
        var places = await new RouteService().SearchPlacesAsync(query.Trim(), origin.Latitude, origin.Longitude);
        if (places.Count == 0) { await DisplayAlert("No results", "Try another name, category, city, or a street address.", "OK"); return null; }
        var choices = places.Select((p, i) => $"{i + 1}. {p.Name} — {p.Address}" + (string.IsNullOrWhiteSpace(p.Attribution) ? "" : $" ({p.Attribution})")).ToArray();
        string? selected = await DisplayActionSheet("Choose a place · Google Maps", "Cancel", null, choices);
        int index = Array.IndexOf(choices, selected);
        if (index < 0) return null;
        var place = places[index];
        // Transient lesson stop only; do not save provider search results into SQLite.
        return new RouteWaypoint { Latitude = place.Latitude, Longitude = place.Longitude, LocationName = $"{place.Name}, {place.Address}" };
    }

    private async Task<bool> ReviewProgressAsync(LessonSettings request)
    {
        bool edit = await DisplayAlert("Lesson progress", "Keep existing recorded practice and pending stops, or update them now. Passing a waypoint does not prove that practice was completed.", "Update", "Keep existing");
        if (!edit) return true;
        foreach (var skill in request.SelectedSkills)
        {
            string unit = skill == "Parking" ? "maneuvers" : skill == "Roundabouts" ? "roundabouts" : skill == "OneWays" ? "left turns" : "minutes";
            string? value = await DisplayPromptAsync("Completed practice", $"Total completed {skill} ({unit})", "Save", "Cancel", keyboard: Keyboard.Numeric, initialValue: request.CompletedPractice.GetValueOrDefault(skill).ToString(System.Globalization.CultureInfo.CurrentCulture));
            if (value == null) return false;
            if (!double.TryParse(value, out double completed) || !double.IsFinite(completed) || completed < 0 || (unit != "minutes" && completed != Math.Floor(completed)))
            { await DisplayAlert("Invalid practice", "Enter a nonnegative amount (whole numbers for maneuver counts).", "OK"); return false; }
            request.CompletedPractice[skill] = completed;
        }
        if (request.UrgentStop != null && !await DisplayAlert("Previous stop", $"Still need to visit {request.UrgentStop.LocationName}?", "Keep", "Already visited / remove")) request.UrgentStop = null;
        foreach (var stop in request.AlongRouteStops.ToList())
            if (!await DisplayAlert("Previous stop", $"Still need to visit {stop.LocationName}?", "Keep", "Already visited / remove")) request.AlongRouteStops.Remove(stop);
        foreach (var parking in request.ParkingPracticeStops.ToList())
            if (!await DisplayAlert("Parking practice", $"Still need the planned parking stop at {parking.Location.LocationName}?", "Keep", "Already done / remove")) request.ParkingPracticeStops.Remove(parking);
        request.AdditionalStops = request.AlongRouteStops.Select(x => x.LocationName).ToList();
        if (request.UrgentStop != null) request.AdditionalStops.Add(request.UrgentStop.LocationName);
        return true;
    }

    private List<RouteWaypoint>? RemainingWaypoints(RouteResult route, bool active)
    {
        if (route.Waypoints.Count < 2) return null;
        int passed = 0;
        if (active)
        {
            if (navigationArrived) passed = route.Waypoints.Count - 2;
            else if (lastNavigationLeg.HasValue && route.NavigationLegs.Count == route.Waypoints.Count - 1) passed = lastNavigationLeg.Value;
            else return null; // never guess which part of a looping route has been driven
        }
        return route.Waypoints.Skip(1 + passed).Take(Math.Max(0, route.Waypoints.Count - 2 - passed)).ToList();
    }

    private static void RecordStop(LessonSettings request, RouteWaypoint waypoint, bool urgent)
    {
        if (urgent)
        {
            if (request.UrgentStop != null) request.AlongRouteStops.Add(request.UrgentStop);
            request.UrgentStop = waypoint;
        }
        else request.AlongRouteStops.Add(waypoint);
        request.AdditionalStops.Add(waypoint.LocationName);
    }

    private bool FitsCurrentDeadline(RouteResult route, LessonSettings request) =>
        route.TotalPlannedSeconds + 300 <= (request.LessonEndTime.HasValue
            ? (request.LessonEndTime.Value - DateTimeOffset.Now).TotalSeconds : (request.DurationMinutes ?? 0) * 60.0);

    private async void OnAddStop(object? sender, EventArgs e)
    {
        if (routeLoading || stopEditing || !routeAvailable) return;
        stopEditing = true;
        AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = false;
        AvoidHighwayControl.IsEnabled = false;
        try
        {
            bool active = lessonTimerStarted;
            if (active && DateTime.Now >= lessonDeadline) { await DisplayAlert("Lesson ended", "The lesson deadline has passed.", "OK"); return; }
            int selected = active ? SelectedRoute - 1 : previewIndex;
            if (selected < 0 || selected >= routes.Count) return;
            var previous = routes[selected];
            var origin = await CurrentStopOriginAsync(active);
            var stop = await ChooseStopAsync(origin);
            if (stop == null) return;
            string? mode = await DisplayActionSheet("Stop priority", "Cancel", null, "Urgent (next stop)", "Along route");
            if (mode != "Urgent (next stop)" && mode != "Along route") return;
            bool urgent = mode == "Urgent (next stop)";
            var request = JsonSerializer.Deserialize<LessonSettings>(JsonSerializer.Serialize(Settings))!;
            if (active && !await ReviewProgressAsync(request)) return;
            if (request.AlongRouteStops.Any(x => SameWaypoint(x, stop)) || (request.UrgentStop != null && SameWaypoint(request.UrgentStop, stop)))
            { await DisplayAlert("Duplicate stop", "That stop is already pending.", "OK"); return; }
            // Preserve original drop-off and deadline; do not use SameAsStart for a moved origin.
            if (active)
            {
                origin = await CurrentStopOriginAsync(true);
                request.StartLatitude = origin.Latitude; request.StartLongitude = origin.Longitude;
                request.StartAddress = ""; request.SameAsStart = false;
                request.LessonEndTime = new DateTimeOffset(lessonDeadline); request.RouteOptions = 1;
            }
            var remaining = RemainingWaypoints(previous, active);
            if (remaining != null && remaining.Any(x => SameWaypoint(x, stop)))
            { await DisplayAlert("Already on route", "This exact waypoint is already on the remaining route.", "OK"); return; }
            StopInsertionResult? proposal = null;
            if (remaining != null)
                proposal = await new RouteService().EvaluateStopAsync(new StopInsertionRequest { Lesson = request, RemainingWaypoints = remaining, Stop = stop, Urgent = urgent });
            if (proposal?.CanInsert == true && proposal.Route != null)
            {
                string? choice = "Keep route + stop";
                if (proposal.RequiresConfirmation)
                {
                    string impact = $"Estimated change: {proposal.AddedMinutes.GetValueOrDefault():+0.0;-0.0;0.0} min. Existing waypoint order can be kept, but roads may change.";
                    if (proposal.LostMinimums.Count > 0) impact += "\nMinimums no longer met: " + string.Join(", ", proposal.LostMinimums);
                    if (proposal.ReducedUsefulSkills.Count > 0) impact += "\nReduced practice: " + string.Join(", ", proposal.ReducedUsefulSkills);
                    choice = await DisplayActionSheet(impact, "Cancel", null, "Keep route + stop", "Replan practice");
                }
                if (choice == "Keep route + stop")
                {
                    if (!FitsCurrentDeadline(proposal.Route, request)) { await DisplayAlert("Route unchanged", "The time remaining has changed. Retry if time permits.", "OK"); return; }
                    RecordStop(request, stop, urgent);
                    ApplyRouteResponse(request, new[] { proposal.Route }, active);
                    await DisplayAlert("Stop added", "Existing remaining waypoint order preserved. Original lesson deadline unchanged.", "OK");
                    return;
                }
                if (choice != "Replan practice") return;
            }
            else
            {
                string reason = proposal?.Reason ?? "The remaining waypoint order cannot be established reliably.";
                if (!await DisplayAlert("Change planned route?", reason + "\nReplanning may replace optional practice locations and reduce practice. Pending required stops and the original deadline will be kept.", "Replan", "Cancel")) return;
            }
            RecordStop(request, stop, urgent);
            if (active && DateTime.Now >= lessonDeadline) { await DisplayAlert("Route unchanged", "The lesson deadline has passed.", "OK"); return; }
            if (await LoadRouteAsync(request, active)) await DisplayAlert("Stop added", "A new route was calculated within the lesson deadline.", "OK");
        }
        catch (Exception ex) { await DisplayAlert("Route unchanged", ex.Message, "OK"); }
        finally
        {
            stopEditing = false;
            AvoidHighwayControl.IsEnabled = !lessonTimerStarted;
            AddStopBtn.IsEnabled = NavigationAddStopBtn.IsEnabled = routeAvailable && !routeLoading;
            Route1GoBtn.IsEnabled = routeAvailable && routes.Count > 0;
            Route2GoBtn.IsEnabled = routeAvailable && routes.Count > 1;
            Route3GoBtn.IsEnabled = routeAvailable && routes.Count > 2;
        }
    }
}
