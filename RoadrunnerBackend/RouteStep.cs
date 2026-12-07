using System.Collections.Generic;

public class RouteStep
{
    public double DurationSeconds { get; set; }

    public double DistanceMeters { get; set; }

    public List<RoadSegment> Segments { get; set; } = new();

    public string Maneuver { get; set; } = "";
}