
namespace Roadrunner;

public class RouteResult
{
    public int DistanceMeters { get; set; }

    public int DurationSeconds { get; set; }

    public string EncodedPolyline { get; set; } = "";
}
