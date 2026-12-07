// Broad-phase grid: the existing distance/bearing matcher remains authoritative.
// Each road is indexed in cells overlapping its padded bounding rectangle.
public sealed class RoadSegmentIndex
{
    private const double CellSize = 0.01;
    // >20m latitude/longitude at latitudes up to 80 degrees.
    private const double Padding = 0.002;
    private readonly List<RoadSegment> all;
    private readonly List<RoadSegment> fallback = new();
    private readonly Dictionary<(int, int), List<RoadSegment>> cells = new();

    private static int Cell(double coordinate) => (int)Math.Floor(coordinate / CellSize);
    private static bool Supported(GeoPoint p) => double.IsFinite(p.Latitude) &&
        double.IsFinite(p.Longitude) && Math.Abs(p.Latitude) <= 79 && Math.Abs(p.Longitude) < 179;

    public RoadSegmentIndex(List<RoadSegment> roads)
    {
        all = roads;
        foreach (var road in roads)
        {
            if (!Supported(road.Start) || !Supported(road.End)) { fallback.Add(road); continue; }
            int south = Cell(Math.Min(road.Start.Latitude, road.End.Latitude) - Padding);
            int north = Cell(Math.Max(road.Start.Latitude, road.End.Latitude) + Padding);
            int west = Cell(Math.Min(road.Start.Longitude, road.End.Longitude) - Padding);
            int east = Cell(Math.Max(road.Start.Longitude, road.End.Longitude) + Padding);
            // Very long segments remain in the fallback rather than expanding the grid.
            if ((long)(north - south + 1) * (east - west + 1) > 256)
            { fallback.Add(road); continue; }
            for (int y = south; y <= north; y++)
                for (int x = west; x <= east; x++)
                {
                    if (!cells.TryGetValue((y, x), out var bucket))
                        cells[(y, x)] = bucket = new List<RoadSegment>();
                    bucket.Add(road);
                }
        }
    }

    public IEnumerable<RoadSegment> Candidates(GeoPoint start)
    {
        if (!Supported(start)) return all;
        if (!cells.TryGetValue((Cell(start.Latitude), Cell(start.Longitude)), out var bucket)) return fallback;
        return fallback.Count == 0 ? bucket : bucket.Concat(fallback);
    }
}
