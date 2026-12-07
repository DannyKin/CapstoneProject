
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

public static class RouteStepParser
{
    public static List<RouteStep> ParseSteps(JsonElement route)
    {
        List<RouteStep> routeSteps = new();
        FreewayAnalyzer analyzer = new();

        foreach (JsonElement leg in
            route.GetProperty("legs").EnumerateArray())
        {
            foreach (JsonElement step in
                leg.GetProperty("steps").EnumerateArray())
            {
                double distanceMeters =
                    step.TryGetProperty("distanceMeters", out var distance)
                    ? distance.GetDouble()
                    : 0;

                string duration =
                    step.TryGetProperty("staticDuration", out var time)
                    ? time.GetString() ?? "0s"
                    : "0s";

                double durationSeconds = double.Parse(
                    duration.TrimEnd('s'),
                    CultureInfo.InvariantCulture);

                string encodedPolyline = step
                    .GetProperty("polyline")
                    .GetProperty("encodedPolyline")
                    .GetString() ?? "";

                List<GeoPoint> points =
                    PolylineDecoder.DecodePolyline(encodedPolyline);

                List<RoadSegment> segments =
                    analyzer.BuildRoadSegments(points);
                string maneuver = "";

                if (step.TryGetProperty(
                        "navigationInstruction", out var instruction) &&
                    instruction.TryGetProperty(
                        "maneuver", out var maneuverValue))
                {
                    maneuver = maneuverValue.GetString() ?? "";
                }
                routeSteps.Add(new RouteStep
                {
                    DistanceMeters = distanceMeters,
                    DurationSeconds = durationSeconds,
                    Segments = segments,
                    Maneuver = maneuver
                });
            }
        }

        return routeSteps;
    }
}
