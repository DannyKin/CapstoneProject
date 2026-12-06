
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

    public SkillFinder(HttpClient httpClient)
    {
        _httpClient = httpClient;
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
        double longitude, double latitude,  List<string> selectedSkills, int durationMinutes)
    {
       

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
       string json = await response.Content.ReadAsStringAsync();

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
}

public class SkillLocation
{
    public double latitude { get; set; }
    public double longitude { get; set; }
    public List<string> SkillTypes { get; set; } = new List<string>();
    public string LocationName { get; set; } = "";
}
