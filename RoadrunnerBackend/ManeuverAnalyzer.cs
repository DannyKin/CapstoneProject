public class ManeuverAnalyzer
{
    public int CountRoundabouts(List<RouteStep> routeSteps)
    {
        int count = 0;
        bool insideRoundabout = false;

        foreach (RouteStep step in routeSteps)
        {
            bool isRoundabout =
                step.Maneuver.StartsWith("ROUNDABOUT");

            if (isRoundabout && !insideRoundabout)
            {
                count++;
            }

            insideRoundabout = isRoundabout;
        }

        return count;
    }

    public int CountOneWayLeftTurns(
        List<RouteStep> routeSteps,
        List<RoadSegment> oneWaySegments)
    {
        int count = 0;
        FreewayAnalyzer analyzer = new();
        var index = new RoadSegmentIndex(oneWaySegments);

        foreach (RouteStep step in routeSteps)
        {
            if (step.Maneuver != "TURN_LEFT" &&
                step.Maneuver != "TURN_SHARP_LEFT" &&
                step.Maneuver != "TURN_SLIGHT_LEFT")
            {
                continue;
            }

            if (step.Segments.Count == 0)
            {
                continue;
            }

            RoadSegment firstSegment = step.Segments[0];

            bool matchesOneWay = index.Candidates(firstSegment.Start).Any(
                road => analyzer.IsRoadMatch(
                    firstSegment, road, true));

            if (matchesOneWay)
            {
                count++;
            }
        }

        return count;
    }

}