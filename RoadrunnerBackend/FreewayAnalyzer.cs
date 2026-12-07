using System;
using System.Collections.Generic;

public class GeoPoint
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class RoadSegment
{
    public GeoPoint Start { get; set; } = new();
    public GeoPoint End { get; set; } = new();
    public bool RequiresSameDirection { get; set; }
}

public class FreewayAnalyzer
{
    private const double DistanceToleranceMeters = 20.0;
    private const double DirectionToleranceDegrees = 30.0;
    private const double MinimumMatchMeters = 200.0;

    public List<RoadSegment> BuildRoadSegments(
        List<GeoPoint> points)
    {
        List<RoadSegment> segments = new();

        for (int i = 0; i < points.Count - 1; i++)
        {
            RoadSegment segment = new()
            {
                Start = points[i],
                End = points[i + 1]
            };

            segments.Add(segment);
        }

        return segments;
    }

    private const double EarthRadiusMeters = 6371000.0;

    private double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180.0;
    }

    private double DistanceInMeters(GeoPoint a, GeoPoint b)
    {
        double lat1 = ToRadians(a.Latitude);
        double lat2 = ToRadians(b.Latitude);

        double deltaLat = lat2 - lat1;
        double deltaLon = ToRadians(b.Longitude - a.Longitude);

        double h =
            Math.Pow(Math.Sin(deltaLat / 2), 2) +
            Math.Cos(lat1) * Math.Cos(lat2) *
            Math.Pow(Math.Sin(deltaLon / 2), 2);

        h = Math.Clamp(h, 0.0, 1.0);

        return 2 * EarthRadiusMeters *
            Math.Asin(Math.Sqrt(h));
    }

    private double DistanceToSegment(
        GeoPoint point, RoadSegment segment)
    {
        double referenceLat = ToRadians(segment.Start.Latitude);

        double segmentX =
            ToRadians(segment.End.Longitude - segment.Start.Longitude)
            * EarthRadiusMeters * Math.Cos(referenceLat);

        double segmentY =
            ToRadians(segment.End.Latitude - segment.Start.Latitude)
            * EarthRadiusMeters;

        double pointX =
            ToRadians(point.Longitude - segment.Start.Longitude)
            * EarthRadiusMeters * Math.Cos(referenceLat);

        double pointY =
            ToRadians(point.Latitude - segment.Start.Latitude)
            * EarthRadiusMeters;

        double lengthSquared =
            segmentX * segmentX + segmentY * segmentY;

        if (lengthSquared == 0)
        {
            return DistanceInMeters(point, segment.Start);
        }

        double dotProduct =
            pointX * segmentX + pointY * segmentY;

        double t = dotProduct / lengthSquared;

        t = Math.Clamp(t, 0.0, 1.0);

        double closestX = t * segmentX;
        double closestY = t * segmentY;

        double differenceX = pointX - closestX;
        double differenceY = pointY - closestY;

        return Math.Sqrt(
            differenceX * differenceX +
            differenceY * differenceY);
    }

    private double GetBearing(RoadSegment segment)
    {
        double lat1 = ToRadians(segment.Start.Latitude);
        double lat2 = ToRadians(segment.End.Latitude);

        double deltaLon = ToRadians(
            segment.End.Longitude - segment.Start.Longitude);

        double y = Math.Sin(deltaLon) * Math.Cos(lat2);

        double x =
            Math.Cos(lat1) * Math.Sin(lat2) -
            Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(deltaLon);

        double bearing = Math.Atan2(y, x) * 180.0 / Math.PI;

        return (bearing + 360.0) % 360.0;
    }

    private double AngleDifference(double bearing1, double bearing2)
    {
        double difference = Math.Abs(bearing1 - bearing2) % 360.0;

        return Math.Min(difference, 360.0 - difference);
    }

    public bool IsRoadMatch(
    RoadSegment routeSegment,
    RoadSegment roadSegment,
    bool requireSameDirection)
    {
        double startDistance = DistanceToSegment(
            routeSegment.Start, roadSegment);

        if (startDistance > DistanceToleranceMeters) return false;

        double endDistance = DistanceToSegment(
            routeSegment.End, roadSegment);
        if (endDistance > DistanceToleranceMeters) return false;

        double routeBearing = GetBearing(routeSegment);
        double roadBearing = GetBearing(roadSegment);

        double directionDifference =
            AngleDifference(routeBearing, roadBearing);

        if (!requireSameDirection && !roadSegment.RequiresSameDirection)
        {
            directionDifference = Math.Min(
                directionDifference,
                180.0 - directionDifference);
        }

        return startDistance <= DistanceToleranceMeters &&
            endDistance <= DistanceToleranceMeters &&
            directionDifference <= DirectionToleranceDegrees;
    }

    private bool IsFreewayMatch(
        RoadSegment routeSegment,
        RoadSegment freewaySegment)
    {
        return IsRoadMatch(
            routeSegment, freewaySegment, true);
    }

    public double CalculateFreewayDistance(
        List<RoadSegment> routeSegments,
        List<RoadSegment> freewaySegments)
    {
        double totalFreewayMeters = 0;
        double continuousMatchMeters = 0;

        var index = new RoadSegmentIndex(freewaySegments);
        foreach (RoadSegment routeSegment in routeSegments)
        {
            bool isMatch = false;

            foreach (RoadSegment freewaySegment in index.Candidates(routeSegment.Start))
            {
                if (IsFreewayMatch(routeSegment, freewaySegment))
                {
                    isMatch = true;
                    break;
                }
            }

            if (isMatch)
            {
                double segmentLength = DistanceInMeters(
                    routeSegment.Start, routeSegment.End);

                continuousMatchMeters += segmentLength;
            }
            else
            {
                if (continuousMatchMeters >= MinimumMatchMeters)
                {
                    totalFreewayMeters += continuousMatchMeters;
                }

                continuousMatchMeters = 0;
            }
        }

        // Handle a route ending on the freeway
        if (continuousMatchMeters >= MinimumMatchMeters)
        {
            totalFreewayMeters += continuousMatchMeters;
        }

        return totalFreewayMeters;
    }
    public double CalculateFreewayDuration(
    List<RouteStep> routeSteps,
    List<RoadSegment> freewaySegments)
    {
        return CalculateRoadDuration(
            routeSteps,
            freewaySegments,
            true,
            MinimumMatchMeters);
    }
    public double CalculateRoadDuration(
    List<RouteStep> routeSteps,
    List<RoadSegment> freewaySegments,
    bool requireSameDirection,
    double minimumMatchMeters)
    {
        double totalFreewaySeconds = 0;
        double continuousMatchSeconds = 0;
        double continuousMatchMeters = 0;

        var index = new RoadSegmentIndex(freewaySegments);
        foreach (RouteStep step in routeSteps)
        {
            double stepGeometryMeters = 0;

            foreach (RoadSegment segment in step.Segments)
            {
                stepGeometryMeters += DistanceInMeters(
                    segment.Start, segment.End);
            }

            foreach (RoadSegment routeSegment in step.Segments)
            {
                double segmentLength = DistanceInMeters(
                    routeSegment.Start, routeSegment.End);

                if (segmentLength == 0)
                {
                    continue;
                }

                bool isMatch = false;

                foreach (RoadSegment freewaySegment in index.Candidates(routeSegment.Start))
                {
                    if (IsRoadMatch(routeSegment, freewaySegment, requireSameDirection))
                    {
                        isMatch = true;
                        break;
                    }
                }

                double segmentSeconds = stepGeometryMeters > 0
                    ? step.DurationSeconds * segmentLength / stepGeometryMeters
                    : 0;

                if (isMatch)
                {
                    continuousMatchSeconds += segmentSeconds;
                    continuousMatchMeters += segmentLength;
                }
                else
                {
                    if (continuousMatchMeters >= minimumMatchMeters)
                    {
                        totalFreewaySeconds += continuousMatchSeconds;
                    }

                    continuousMatchMeters = 0;
                    continuousMatchSeconds = 0;
                }
            }
        }

        if (continuousMatchMeters >= MinimumMatchMeters)
        {
            totalFreewaySeconds += continuousMatchSeconds;
        }

        return totalFreewaySeconds;
    }

    public (double South, double West, double North, double East)
        GetRouteBounds(List<GeoPoint> points)
    {
        if (points.Count == 0)
        {
            throw new ArgumentException("Route has no coordinates.");
        }

        double south = points[0].Latitude;
        double north = points[0].Latitude;
        double west = points[0].Longitude;
        double east = points[0].Longitude;

        foreach (GeoPoint point in points)
        {
            south = Math.Min(south, point.Latitude);
            north = Math.Max(north, point.Latitude);
            west = Math.Min(west, point.Longitude);
            east = Math.Max(east, point.Longitude);
        }

        const double bufferMeters = 100.0;

        double middleLatitude = (south + north) / 2.0;

        double latitudeBuffer =
            bufferMeters / 111320.0;

        double longitudeBuffer =
            bufferMeters /
            (111320.0 * Math.Cos(ToRadians(middleLatitude)));

        return (
            south - latitudeBuffer,
            west - longitudeBuffer,
            north + latitudeBuffer,
            east + longitudeBuffer
        ); ;
    }






}