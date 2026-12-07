
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using System.Globalization;
using System.Text.Json;


public class SkillFinder
{
    private readonly HttpClient _httpClient;
    private readonly LocalRoadService? _localRoadService;

    public SkillFinder(
     HttpClient httpClient,
     string? databasePath = null)
    {
        _httpClient = httpClient;

        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Roadrunner-Capstone/1.0");

        if (databasePath != null)
        {
            _localRoadService =
                new LocalRoadService(databasePath);
        }
    }

    private async Task<string> SendOverpassQueryAsync(string query)
    {
        string cacheDirectory = Path.Combine(
    AppContext.BaseDirectory, "OverpassCache");

        Directory.CreateDirectory(cacheDirectory);

        string cacheKey = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                Encoding.UTF8.GetBytes(query)));

        string cachePath = Path.Combine(
            cacheDirectory, cacheKey + ".json");

        if (File.Exists(cachePath) &&
            DateTime.UtcNow - File.GetLastWriteTimeUtc(cachePath)
                < TimeSpan.FromHours(24))
        {
            Console.WriteLine("Using cached Overpass data.");

            return await File.ReadAllTextAsync(cachePath);
        }
        const int maxAttempts = 3;


        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            using var content = new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                { "data", query }
                });

            using var response = await _httpClient.PostAsync(
                "https://ovp.dresel.systems/api-na/interpreter",
                content);

            string result = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode &&
                result.TrimStart().StartsWith("{"))
            {
                await File.WriteAllTextAsync(cachePath, result);

                return result;
            }

            bool temporaryError =
                result.Contains("duplicate_query") ||
                (int)response.StatusCode == 429 ||
                (int)response.StatusCode == 503 ||
                (int)response.StatusCode == 504;

            if (!temporaryError || attempt == maxAttempts)
            {
                throw new HttpRequestException(
                    $"Overpass request failed: {response.StatusCode}. {result}");
            }

            Console.WriteLine(
                $"Overpass attempt {attempt} failed. Retrying...");

            await Task.Delay(TimeSpan.FromSeconds(5 * attempt));
        }

        throw new HttpRequestException("Overpass unavailable.");
    }

    private string GetSkillQuery(string skillType)
    {
        return skillType switch
        {
            "Roundabouts" => "[\"junction\"=\"roundabout\"]",
            "OneWays" => "[\"oneway\"=\"yes\"]",
            "Freeway" => "[\"highway\"=\"motorway\"]",
            _ => throw new NotSupportedException(
                $"Skill type '{skillType}' is not supported yet.")
        };

    }

    public async Task<List<SkillLocation>> FindSkillLocationsAsync(
        double longitude, double latitude, List<string> selectedSkills, int durationMinutes)
    {
        if (_localRoadService?.IsAvailable() == true)
        {
            Console.WriteLine("Searching local road database.");

            int localSearchRadius =
                Math.Max(selectedSkills.Contains("Freeway") ? 15000 : 5000,
                    Math.Clamp(durationMinutes * 150, 5000, 20000));

            return _localRoadService.FindSkillLocations(
                latitude,
                longitude,
                selectedSkills,
                localSearchRadius);
        }

        int searchRadius = 5000; // meters
        StringBuilder query = new StringBuilder();

        query.AppendLine("[out:json];");
        query.AppendLine("(");
        foreach (string skill in selectedSkills)
        {
            string filter = GetSkillQuery(skill);

            query.AppendLine(
            FormattableString.Invariant(
                $"way(around:{searchRadius},{latitude},{longitude}){filter};"));
        }
        query.AppendLine(");");
        query.AppendLine("out center;");
        using var content = new FormUrlEncodedContent(
        new Dictionary<string, string>
        {
            { "data", query.ToString() }
        });

        using var response = await _httpClient.PostAsync(
        "https://ovp.dresel.systems/api-na/interpreter",
        content);
        if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {

            throw new HttpRequestException("Overpass is rate-limiting Roadrunner.");


        }



        response.EnsureSuccessStatusCode();
        string json = await SendOverpassQueryAsync(query.ToString());

        Console.WriteLine($"Overpass content type: {response.Content.Headers.ContentType}");
        Console.WriteLine($"Overpass response: {json}");
        if (!json.TrimStart().StartsWith("{"))
        {
            throw new HttpRequestException(
                "Overpass returned an error instead of JSON road data.");
        }

        using JsonDocument document = JsonDocument.Parse(json);

        JsonElement elements = document.RootElement.GetProperty("elements");

        List<SkillLocation> locations = new List<SkillLocation>();

        foreach (JsonElement element in elements.EnumerateArray())
        {
            if (!element.TryGetProperty("center", out JsonElement center))
            {
                continue;
            }

            double lat = center.GetProperty("lat").GetDouble();
            double lon = center.GetProperty("lon").GetDouble();
            if (!element.TryGetProperty("tags", out JsonElement tags))
            {
                continue;
            }

            List<string> skillTypes = new List<string>();

            bool isRoundabout =
                tags.TryGetProperty("junction", out JsonElement junction) &&
                junction.GetString() == "roundabout";

            string highwayType =
                tags.TryGetProperty("highway", out JsonElement highway)
                    ? highway.GetString() ?? ""
                    : "";

            bool isFreeway = highwayType == "motorway";

            bool isFreewayRamp = highwayType == "motorway_link";

            bool isOneWay =
                tags.TryGetProperty("oneway", out JsonElement oneway) &&
                oneway.GetString() == "yes";

            if (isRoundabout)
            {
                skillTypes.Add("Roundabouts");
            }
            else if (isFreeway)
            {
                skillTypes.Add("Freeway");
            }
            else if (isOneWay && !isFreewayRamp &&
                    (highwayType == "residential" ||
                    highwayType == "primary" ||
                    highwayType == "secondary" ||
                    highwayType == "tertiary" ||
                    highwayType == "unclassified"))
            {
                skillTypes.Add("OneWays");
            }
            if (skillTypes.Count > 0)
            {
                locations.Add(new SkillLocation
                {
                    latitude = lat,
                    longitude = lon,
                    SkillTypes = skillTypes,
                    LocationName = string.Join(", ", skillTypes)
                });
            }

        }


        return locations;
    }
    public Dictionary<string, List<RoadSegment>> FindSkillGeometry(
    double south,
    double west,
    double north,
    double east,
    List<string> selectedSkills)
    {
        if (_localRoadService?.IsAvailable() == true)
        {
            return _localRoadService.FindSkillGeometry(
                south,
                west,
                north,
                east,
                selectedSkills);
        }

        throw new InvalidOperationException(
            "Local road database is unavailable.");
    }
    public async Task<List<RoadSegment>> FindFreewayGeometryAsync(
    double south,
    double west,
    double north,
    double east)
    {
        if (_localRoadService?.IsAvailable() == true)
        {
            Console.WriteLine("Using local freeway geometry.");

            return _localRoadService.FindFreewayGeometry(
                south,
                west,
                north,
                east);
        }
        FreewayAnalyzer analyzer = new FreewayAnalyzer();

        List<RoadSegment> freewaySegments = new();

        string query = FormattableString.Invariant(
            $"[out:json];way({south},{west},{north},{east})[\"highway\"=\"motorway\"];out geom;");

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                    { "data", query }
            });

        using var response = await _httpClient.PostAsync(
            "https://ovp.dresel.systems/api-na/interpreter",
            content);

        response.EnsureSuccessStatusCode();

        string json = await SendOverpassQueryAsync(query);

        using JsonDocument document = JsonDocument.Parse(json);

        JsonElement elements =
            document.RootElement.GetProperty("elements");

        foreach (JsonElement element in elements.EnumerateArray())
        {
            if (!element.TryGetProperty(
                "geometry", out JsonElement geometry))
            {
                continue;
            }

            List<GeoPoint> points = new();

            foreach (JsonElement coordinate in geometry.EnumerateArray())
            {
                points.Add(new GeoPoint
                {
                    Latitude = coordinate.GetProperty("lat").GetDouble(),
                    Longitude = coordinate.GetProperty("lon").GetDouble()
                });
            }

            List<RoadSegment> newSegments =
                analyzer.BuildRoadSegments(points);

            freewaySegments.AddRange(newSegments);
        }

        Console.WriteLine(
            $"Freeway segments found: {freewaySegments.Count}");

        return freewaySegments;
    }

}

public class SkillLocation
{
    public double latitude { get; set; }
    public double longitude { get; set; }
    public List<string> SkillTypes { get; set; } = new List<string>();
    public string LocationName { get; set; } = "";
}
