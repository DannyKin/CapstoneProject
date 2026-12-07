using MaplibreNative.Routing.Core.Models;
using MaplibreNative.Routing.Core.Utils;
namespace Roadrunner;

// AI-assisted integration: convert Google step geometry to the upstream tracker model.
public static class NavigationRouteAdapter
{
    public static DirectionsRoute Create(RouteResult result)
    {
        List<RouteLeg> legs = new();
        foreach (var source in result.NavigationLegs)
        {
            List<(double Lon, double Lat)> shape = new();
            List<LegStep> steps = new();
            foreach (var step in source.Steps)
            {
                var points = RoutePolylineDecoder.Decode(step.EncodedPolyline);
                if (points.Count < 2) continue;
                var first = (Lon: points[0].Longitude, Lat: points[0].Latitude);
                if (shape.Count > 0 && RouteUtils.HaversineMeters(shape[^1].Lat, shape[^1].Lon, first.Lat, first.Lon) > 15)
                    throw new InvalidOperationException("Navigation step geometry is discontinuous.");
                int start = shape.Count == 0 ? 0 : shape.Count - 1;
                foreach (var point in points)
                {
                    var pair = (Lon: point.Longitude, Lat: point.Latitude);
                    if (shape.Count == 0 || shape[^1] != pair) shape.Add(pair);
                }
                if (shape.Count - 1 <= start) continue;
                steps.Add(new LegStep { BeginShapeIndex = start, EndShapeIndex = shape.Count - 1,
                    Distance = step.DistanceMeters, Duration = step.DurationSeconds,
                    Instruction = string.IsNullOrWhiteSpace(step.Instruction) ? "Follow the planned road" : step.Instruction,
                    Type = ManeuverType.None, ManeuverLocation = shape[start] });
            }
            if (shape.Count < 2 || steps.Count == 0) continue;
            steps.Add(new LegStep { BeginShapeIndex = shape.Count - 1, EndShapeIndex = shape.Count - 1,
                Instruction = "Reach the next planned stop", Type = ManeuverType.Destination, ManeuverLocation = shape[^1] });
            legs.Add(new RouteLeg { Shape = shape, Steps = steps, Distance = RouteGeometry.Cumulative(shape)[^1], Duration = steps.Sum(s => s.Duration) });
        }
        if (legs.Count == 0 || legs.Count != result.NavigationLegs.Count) throw new InvalidOperationException("No complete navigation geometry was returned.");
        return new DirectionsRoute { Legs = legs, Distance = legs.Sum(l => l.Distance), Duration = result.DurationSeconds, Profile = RouteProfile.Auto };
    }
}
