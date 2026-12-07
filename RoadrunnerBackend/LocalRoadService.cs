
using Microsoft.Data.Sqlite;
using System.Text.Json;

public class LocalRoadService
{
    private readonly string databasePath;

    public LocalRoadService(string databasePath)
    {
        this.databasePath = databasePath;
    }

    public bool IsAvailable()
    {
        return File.Exists(databasePath);
    }

    private SqliteConnection OpenConnection()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly
        };

        SqliteConnection connection =
            new(connectionString.ToString());

        connection.Open();

        return connection;
    }

    private SqliteCommand CreateBoundsQuery(
        SqliteConnection connection,
        double south,
        double west,
        double north,
        double east)
    {
        var command = connection.CreateCommand();

        command.CommandText = """
            SELECT r.highway,
                   r.junction,
                   r.oneway,
                r.name,
                r.geometry,
                r.maxspeed,
                r.surface,
                r.lanes,
                r.access,
                r.motor_vehicle,
                r.motorcar            FROM roads r
            JOIN road_index i ON r.id = i.id
            WHERE i.max_latitude >= $south
              AND i.min_latitude <= $north
              AND i.max_longitude >= $west
              AND i.min_longitude <= $east
            """;

        command.Parameters.AddWithValue("$south", south);
        command.Parameters.AddWithValue("$west", west);
        command.Parameters.AddWithValue("$north", north);
        command.Parameters.AddWithValue("$east", east);

        return command;
    }

    private List<GeoPoint> ParseGeometry(string geometry)
    {
        List<GeoPoint> points = new();

        using JsonDocument document =
            JsonDocument.Parse(geometry);

        foreach (JsonElement coordinate in
                 document.RootElement.EnumerateArray())
        {
            points.Add(new GeoPoint
            {
                Longitude = coordinate[0].GetDouble(),
                Latitude = coordinate[1].GetDouble()
            });
        }

        return points;
    }

    public Dictionary<string, List<RoadSegment>> FindSkillGeometry(
        double south,
        double west,
        double north,
        double east,
        List<string> selectedSkills)
    {
        Dictionary<string, List<RoadSegment>> skillGeometry = new();

        foreach (string skill in selectedSkills.Distinct())
        {
            skillGeometry[skill] = new List<RoadSegment>();
        }

        FreewayAnalyzer analyzer = new();

        using var connection = OpenConnection();

        using var command = CreateBoundsQuery(
            connection, south, west, north, east);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            string highway = ReadTag(reader, 0);
            string junction = ReadTag(reader, 1);
            string oneway = ReadTag(reader, 2);
            string maxspeed = ReadTag(reader, 5);
            string surface = ReadTag(reader, 6);
            string access = ReadTag(reader, 8);
            string motorVehicle = ReadTag(reader, 9);
            string motorcar = ReadTag(reader, 10);

            List<string> skillTypes = ClassifyRoad(
                highway,
                junction,
                oneway,
                maxspeed,
                surface,
                access,
                motorVehicle,
                motorcar);

            skillTypes = skillTypes
                .Where(skill => skillGeometry.ContainsKey(skill))
                .ToList();

            if (skillTypes.Count == 0)
            {
                continue;
            }

            List<GeoPoint> points =
                ParseGeometry(reader.GetString(4));

            if (oneway == "-1")
            {
                points.Reverse();
            }

            List<RoadSegment> segments =
                analyzer.BuildRoadSegments(points);

            foreach (RoadSegment segment in segments)
                segment.RequiresSameDirection = oneway == "yes" || oneway == "-1" ||
                    junction == "roundabout" || (highway == "motorway" && oneway != "no");

            foreach (string skill in skillTypes)
            {
                skillGeometry[skill].AddRange(segments);
            }
        }

        return skillGeometry;
    }

    public List<RoadSegment> FindFreewayGeometry(
        double south,
        double west,
        double north,
        double east)
    {
        List<RoadSegment> freewaySegments = new();

        FreewayAnalyzer analyzer = new();

        using var connection = OpenConnection();

        using var command = CreateBoundsQuery(
            connection, south, west, north, east);

        command.CommandText +=
            " AND r.highway = 'motorway'";

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            List<GeoPoint> points =
                ParseGeometry(reader.GetString(4));

            if (reader.GetString(2) == "-1")
            {
                points.Reverse();
            }

            freewaySegments.AddRange(
                analyzer.BuildRoadSegments(points));
        }

        Console.WriteLine(
            $"Local freeway segments: {freewaySegments.Count}");

        return freewaySegments;
    }
    private double ParseSpeedMph(string maxspeed)
    {
        if (string.IsNullOrWhiteSpace(maxspeed))
        {
            return 0;
        }

        string value = maxspeed.Trim().ToLowerInvariant();

        bool isMph = value.EndsWith("mph");

        value = value.Replace("mph", "")
                     .Replace("km/h", "")
                     .Trim();

        if (!double.TryParse(
            value,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out double speed))
        {
            return 0;
        }

        return isMph ? speed : speed / 1.609344;
    }
    private List<string> ClassifyRoad(
    string highway,
    string junction,
    string oneway,
    string maxspeed,
    string surface,
    string access,
    string motorVehicle,
    string motorcar)
    {
        List<string> skillTypes = new();

        // Reject unsuitable roads
        if (access == "private" || access == "no" ||
            motorVehicle == "private" || motorVehicle == "no" ||
            motorcar == "private" || motorcar == "no" ||
            highway == "construction" ||
            highway == "proposed")
        {
            return skillTypes;
        }

        bool isRoundabout = junction == "roundabout";

        bool isLocalRoad =
            highway == "residential" ||
            highway == "living_street";

        bool isMajorRoad =
            highway == "trunk" ||
            highway == "primary" ||
            highway == "secondary";

        bool isMinorRoad =
            highway == "tertiary" ||
            highway == "unclassified";

        // Convert speed limit into mph
        double speedMph = ParseSpeedMph(maxspeed);

        if (isRoundabout)
        {
            skillTypes.Add("Roundabouts");
        }

        if (highway == "motorway")
        {
            skillTypes.Add("Freeway");
        }

        if (isLocalRoad)
        {
            skillTypes.Add("Residential");
        }

        if (!isRoundabout &&
            (oneway == "yes" || oneway == "-1") &&
            (isLocalRoad || isMajorRoad || isMinorRoad) &&
            highway != "trunk")
        {
            skillTypes.Add("OneWays");
        }

        if (isMajorRoad && speedMph >= 45)
        {
            skillTypes.Add("Highway");
        }

        if ((isMajorRoad || isMinorRoad) &&
            speedMph > 0 && speedMph <= 35)
        {
            skillTypes.Add("City");
        }

        if ((isMinorRoad || highway == "secondary") &&
            speedMph >= 45 &&
            surface != "gravel" &&
            surface != "dirt" &&
            surface != "unpaved")
        {
            skillTypes.Add("BackRoads");
        }

        return skillTypes;
    }
    public List<SkillLocation> FindSkillLocations(
        double latitude,
        double longitude,
        List<string> selectedSkills,
        int searchRadius = 5000)
    {
        List<SkillLocation> locations = new();

        double latitudeOffset = searchRadius / 111320.0;

        double longitudeOffset = searchRadius /
            (111320.0 * Math.Cos(latitude * Math.PI / 180));

        using var connection = OpenConnection();

        using var command = CreateBoundsQuery(
            connection,
            latitude - latitudeOffset,
            longitude - longitudeOffset,
            latitude + latitudeOffset,
            longitude + longitudeOffset);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            string highway = ReadTag(reader, 0);
            string junction = ReadTag(reader, 1);
            string oneway = ReadTag(reader, 2);
            string name = ReadTag(reader, 3);
            string maxspeed = ReadTag(reader, 5);
            string surface = ReadTag(reader, 6);
            string access = ReadTag(reader, 8);
            string motorVehicle = ReadTag(reader, 9);
            string motorcar = ReadTag(reader, 10);

            List<string> skillTypes = ClassifyRoad(
                highway,
                junction,
                oneway,
                maxspeed,
                surface,
                access,
                motorVehicle,
                motorcar);

            skillTypes = skillTypes
                .Where(skill => selectedSkills.Contains(skill))
                .ToList();

            if (skillTypes.Count == 0)
            {
                continue;
            }

            List<GeoPoint> points =
                ParseGeometry(reader.GetString(4));

            if (points.Count == 0)
            {
                continue;
            }

            GeoPoint center = points[points.Count / 2];

            locations.Add(new SkillLocation
            {
                latitude = center.Latitude,
                longitude = center.Longitude,
                SkillTypes = skillTypes,
                LocationName = string.IsNullOrWhiteSpace(name)
                    ? string.Join(", ", skillTypes)
                    : name
            });
        }

        Console.WriteLine(
            $"Local skill locations found: {locations.Count}");

        return locations;
    }
    private string ReadTag(SqliteDataReader reader, int index)
    {
        return reader.IsDBNull(index)
            ? string.Empty
            : reader.GetString(index);
    }

}
