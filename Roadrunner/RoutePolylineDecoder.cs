namespace Roadrunner;

public static class RoutePolylineDecoder
{
    public static List<Location> Decode(string encoded)
    {
        List<Location> points = new();
        int index = 0, latitude = 0, longitude = 0;
        int ReadDelta()
        {
            int result = 0, shift = 0, b;
            do
            {
                if (index >= encoded.Length || shift > 30) throw new FormatException("Invalid route polyline.");
                b = encoded[index++] - 63;
                if (b < 0 || b > 63) throw new FormatException("Invalid route polyline.");
                result |= (b & 31) << shift;
                shift += 5;
            } while (b >= 32);
            return (result & 1) != 0 ? ~(result >> 1) : result >> 1;
        }
        while (index < encoded.Length)
        {
            latitude += ReadDelta(); longitude += ReadDelta();
            points.Add(new Location(latitude / 100000.0, longitude / 100000.0));
        }
        return points;
    }
}
