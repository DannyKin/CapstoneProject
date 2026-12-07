
using System;
using System.Collections.Generic;

public static class PolylineDecoder
{
    public static List<GeoPoint> DecodePolyline(
        string encodedPolyline)
    {
        List<GeoPoint> points = new();

        int index = 0;
        int latitude = 0;
        int longitude = 0;

        while (index < encodedPolyline.Length)
        {
            latitude += DecodeValue(encodedPolyline, ref index);
            longitude += DecodeValue(encodedPolyline, ref index);

            points.Add(new GeoPoint
            {
                Latitude = latitude / 100000.0,
                Longitude = longitude / 100000.0
            });
        }

        return points;
    }

    private static int DecodeValue(
        string encodedPolyline, ref int index)
    {
        int result = 0;
        int shift = 0;
        int value;

        do
        {
            if (index >= encodedPolyline.Length || shift > 30)
            {
                throw new FormatException("Invalid encoded polyline.");
            }

            value = encodedPolyline[index++] - 63;

            if (value < 0 || value > 63)
            {
                throw new FormatException("Invalid polyline character.");
            }

            result |= (value & 0x1F) << shift;
            shift += 5;

        } while (value >= 0x20);

        return (result & 1) != 0
            ? ~(result >> 1)
            : result >> 1;
    }
}
