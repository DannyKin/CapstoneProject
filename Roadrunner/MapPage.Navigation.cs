using MaplibreNative.Routing.Core.Models;
using MaplibreNative.Routing.Core.Navigation;
using MaplibreNative.Routing.Core.Utils;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Media;
using DistanceUnits = MaplibreNative.Routing.Core.Utils.DistanceUnits;
using System.Text.RegularExpressions;
namespace Roadrunner;

public partial class MapPage
{
    private IDispatcherTimer? navigationTimer;
    private RouteProgressTracker? tracker;
    private ManeuverAnnouncerHelper? announcer;
    private DirectionsRoute? navigationRoute;
    private double[][]? cumulative;
    private int demoLeg;
    private double demoMeters;
    private bool speaking;
    private CancellationTokenSource? gpsCancellation;
    private bool gpsBusy;
    private bool IsSimulation => DeviceInfo.DeviceType == DeviceType.Virtual;
    private bool voiceEnabled = false;
    private CancellationTokenSource? speechCancellation;
    private readonly DistanceFormatter distanceFormatter = new(DistanceUnits.Imperial);

    private void StartNavigationPreview(RouteResult route)
    {
        StopNavigationPreview();
        DirectionsDrawer.IsVisible = true;
        followPosition = true;
        lastMapPosition = null;
        lastNavigationLeg = null;
        navigationArrived = false;
        ApproachingObjective.IsVisible = false;
        UpdateGoogleMapRoute(route, true);
        DirectionDistance.Text = IsSimulation ? "Simulation only" : "Waiting for GPS";
        DirectionInstruction.Text = "Navigation preview ready";
        FullDirectionInstruction.Text = "";
        DirectionSymbol.Text = "↑";
        DirectionFollowing.Text = IsSimulation ? "Google Maps • Simulated position • Not for driving" : "GPS prototype • Follow road signs";
        try
        {
            navigationRoute = NavigationRouteAdapter.Create(route);
            tracker = new RouteProgressTracker(navigationRoute);
            cumulative = navigationRoute.Legs.Select(l => RouteGeometry.Cumulative(l.Shape)).ToArray();
            demoLeg = 0; demoMeters = 0;
            announcer = new ManeuverAnnouncerHelper(distanceFormatter);
            speechCancellation = new CancellationTokenSource();
            announcer.AnnouncementNeeded += SpeakAnnouncement;
            navigationTimer = Dispatcher.CreateTimer();
            gpsCancellation = new CancellationTokenSource();
            navigationTimer.Interval = IsSimulation ? TimeSpan.FromMilliseconds(500) : TimeSpan.FromSeconds(1);
            navigationTimer.Tick += NavigationTick;
            navigationTimer.Start();
            NavigationTick(this, EventArgs.Empty);
        }
        catch (Exception ex) { StopNavigationPreview(); DirectionInstruction.Text = "Navigation preview unavailable: " + ex.Message; }
    }

    private async void NavigationTick(object? sender, EventArgs e)
    {
        if (tracker == null || navigationRoute == null || cumulative == null || routeLoading || stopEditing || gpsBusy) return;
        var session = gpsCancellation;
        if (session == null) return;
        gpsBusy = true;
        try
        {
            RouteProgress progress;
            if (IsSimulation)
            {
                var leg = navigationRoute.Legs[demoLeg];
                var distances = cumulative[demoLeg];
                var position = RouteGeometry.PointAlong(leg.Shape, distances, demoMeters);
                UpdateGoogleMapPosition(position.Lat, position.Lon);
                progress = tracker.Update(new LocationFix(position.Lat, position.Lon, 0, position.Bearing, 12));
                if (progress.CurrentLegIndex != demoLeg) { demoLeg = progress.CurrentLegIndex; demoMeters = 0; }
                else demoMeters = Math.Min(distances[^1], demoMeters + 6);
            }
            else
            {
                var permission = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
                if (permission != PermissionStatus.Granted)
                    permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                if (permission != PermissionStatus.Granted) throw new InvalidOperationException("Location permission is required.");
                var fix = await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(5)), session.Token);
                if (session != gpsCancellation || tracker == null || routeLoading || stopEditing) return;
                if (fix == null || fix.Accuracy is null || fix.Accuracy > 35 || fix.Accuracy < 0 || DateTimeOffset.UtcNow - fix.Timestamp > TimeSpan.FromSeconds(15))
                {
                    DirectionDistance.Text = "Waiting for GPS";
                    DirectionInstruction.Text = "Location accuracy too low";
                    DirectionFollowing.Text = "Navigation paused until a reliable GPS fix is available";
                    return;
                }
                UpdateGoogleMapPosition(fix.Latitude, fix.Longitude);
                try { progress = tracker.Update(new LocationFix(fix.Latitude, fix.Longitude, fix.Accuracy, fix.Course, fix.Speed)); }
                catch (InvalidOperationException)
                {
                    lastNavigationLeg = null;
                    DirectionDistance.Text = "Off route / GPS uncertain";
                    DirectionInstruction.Text = "Route guidance paused";
                    DirectionFollowing.Text = "Park safely before replanning. No automatic rerouting.";
                    DirectionSymbol.Text = "!";
                    return;
                }
            }
            lastNavigationLeg = progress.CurrentLegIndex;
            if (progress.HasArrived)
            {
                navigationArrived = true;
                StopNavigationPreview(); DirectionDistance.Text = IsSimulation ? "Simulation complete" : "Destination reached";
                DirectionInstruction.Text = "Reached the planned destination"; FullDirectionInstruction.Text = ""; DirectionSymbol.Text = "✓"; return;
            }
            DirectionDistance.Text = distanceFormatter.Short(progress.StepDistanceRemainingMeters);
            string instruction = progress.UpcomingStep?.Instruction ?? progress.CurrentStep.Instruction;
            DirectionInstruction.Text = CompactInstruction(instruction);
            FullDirectionInstruction.Text = instruction;
            DirectionSymbol.Text = InstructionSymbol(instruction);
            DirectionFollowing.Text = IsSimulation ? "Google Maps • Simulated position • Not for driving" : "GPS prototype • Follow road signs";
            UpdateApproachingStop(progress);
            if (voiceEnabled) announcer?.Update(progress);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (session == gpsCancellation) { DirectionDistance.Text = "Navigation paused"; DirectionInstruction.Text = ex.Message; } }
        finally { gpsBusy = false; }
    }

    // Show the next actual waypoint, not a hard-coded example; distance is an estimate.
    private void UpdateApproachingStop(RouteProgress progress)
    {
        int routeIndex = SelectedRoute - 1;
        if (routeIndex < 0 || routeIndex >= routes.Count || routes[routeIndex].Waypoints.Count != progress.Route.Legs.Count + 1)
        { ApproachingObjective.IsVisible = false; return; }
        int nextIndex = progress.CurrentLegIndex + 1;
        double remaining = Math.Max(0, progress.CurrentLeg.Distance - progress.LegDistanceTraveledMeters);
        var waypoint = routes[routeIndex].Waypoints[nextIndex];
        ApproachingObjective.IsVisible = nextIndex < routes[routeIndex].Waypoints.Count - 1 && remaining <= 500;
        if (ApproachingObjective.IsVisible)
            ApproachingObjectiveText.Text = (waypoint.SkillTypes.Count > 0 ? string.Join(", ", waypoint.SkillTypes) : waypoint.LocationName) + " • " + distanceFormatter.Short(remaining);
    }

    // Compact display only; the original instruction is retained below and for speech.
    private static string CompactInstruction(string instruction)
    {
        string first = Regex.Split(instruction.Trim(), @"\r?\n|(?<=[.!?])\s+")[0];
        var exit = Regex.Match(first, @"\b(\d+(?:st|nd|rd|th))\s+exit\b", RegexOptions.IgnoreCase);
        if (exit.Success && (first.Contains("circle", StringComparison.OrdinalIgnoreCase) || first.Contains("roundabout", StringComparison.OrdinalIgnoreCase)))
        {
            var road = Regex.Match(first, @"\b(?:onto|toward|towards)\s+(.+)$", RegexOptions.IgnoreCase);
            return "Roundabout — " + exit.Groups[1].Value + " exit" + (road.Success ? "\n" + road.Groups[1].Value : "");
        }
        return first;
    }

    private static string InstructionSymbol(string instruction)
    {
        string text = instruction.ToLowerInvariant();
        if (text.Contains("roundabout") || text.Contains("traffic circle")) return "⟳";
        if (text.Contains("u-turn") || text.Contains("u turn")) return "↶";
        if (text.Contains("left")) return "←";
        if (text.Contains("right")) return "→";
        return "↑";
    }

    private async void SpeakAnnouncement(object? sender, ManeuverAnnouncementEventArgs e)
    {
        if (speaking || speechCancellation == null || string.IsNullOrWhiteSpace(e.Text)) return;
        speaking = true;
        try { await TextToSpeech.Default.SpeakAsync(e.Text, cancelToken: speechCancellation.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        finally { speaking = false; }
    }

    private void StopNavigationPreview()
    {
        gpsCancellation?.Cancel(); gpsCancellation?.Dispose(); gpsCancellation = null;
        if (navigationTimer != null) { navigationTimer.Stop(); navigationTimer.Tick -= NavigationTick; navigationTimer = null; }
        if (announcer != null) announcer.AnnouncementNeeded -= SpeakAnnouncement;
        speechCancellation?.Cancel(); speechCancellation?.Dispose(); speechCancellation = null;
        ApproachingObjective.IsVisible = false;
        announcer = null; tracker = null; navigationRoute = null; cumulative = null;
    }
}
