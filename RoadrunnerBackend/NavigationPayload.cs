using System.Text.Json;
using System.Globalization;

// AI-assisted adapter. The Google response already contains these steps.
public record NavigationStepPayload(string Instruction, string Maneuver, string EncodedPolyline, int DistanceMeters, double DurationSeconds);
public record NavigationLegPayload(List<NavigationStepPayload> Steps);
public static class NavigationPayload
{
    public static List<NavigationLegPayload> Read(JsonElement route)
    {
        List<NavigationLegPayload> result = new();
        if (!route.TryGetProperty("legs", out var legs)) return result;
        foreach (var leg in legs.EnumerateArray())
        {
            List<NavigationStepPayload> steps = new();
            if (!leg.TryGetProperty("steps", out var rawSteps)) return new();
            foreach (var step in rawSteps.EnumerateArray())
            {
                string instruction = "", maneuver = "", line = "";
                if (step.TryGetProperty("navigationInstruction", out var nav))
                {
                    if (nav.TryGetProperty("instructions", out var text)) instruction = text.GetString() ?? "";
                    if (nav.TryGetProperty("maneuver", out var m)) maneuver = m.GetString() ?? "";
                }
                if (step.TryGetProperty("polyline", out var poly) && poly.TryGetProperty("encodedPolyline", out var encoded)) line = encoded.GetString() ?? "";
                int distance = step.TryGetProperty("distanceMeters", out var d) ? d.GetInt32() : 0;
                double duration = 0;
                if (step.TryGetProperty("staticDuration", out var t)) double.TryParse(t.GetString()?.TrimEnd('s'), NumberStyles.Float, CultureInfo.InvariantCulture, out duration);
                if (string.IsNullOrEmpty(line)) { if (distance == 0) continue; return new(); }
                steps.Add(new(instruction, maneuver, line, distance, duration));
            }
            if (steps.Count > 0) result.Add(new(steps));
        }
        return result;
    }
}
