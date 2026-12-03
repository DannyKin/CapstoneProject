using System;
using System.Collections.Generic;
using System.Linq;
//this class will find which roads generated from skillfiner will be best to use in the lesson 
public class RouteGenerator
{
    public List<SkillLocation> SelectCandidates(
        List<SkillLocation> locations,
        List<string> selectedSkills,
        double startLatitude,
        double startLongitude)
    {
        List<SkillLocation> candidates = new List<SkillLocation>();

        foreach (string skill in selectedSkills) 
        {
           List<SkillLocation> candidates = locations
            .Where(location =>
                selectedSkills.Any(skill =>
                    location.SkillTypes.Contains(skill)))
            .ToList();

        return candidates;
        }

       
    }   

    public List<object> BuildWaypoints(
    List<SkillLocation> selectedLocations)
    {
    List<object> waypoints = new();

    foreach (SkillLocation location in selectedLocations)
    {
        object waypoint = new
        {
            location = new
            {
                latLng = new
                {
                    latitude = location.latitude,
                    longitude = location.longitude
                }
            }
        };

               waypoints.Add(waypoint);
    }

    return waypoints;
}
//need to add these methods bc the api lists roundabouts as different locations
private double DistanceInMeters(
    SkillLocation first,
    SkillLocation second)
{
    const double earthRadius = 6371000;

    double lat1 = first.latitude * Math.PI / 180;
    double lat2 = second.latitude * Math.PI / 180;
    double latDifference = (second.latitude - first.latitude) * Math.PI / 180;
    double lonDifference = (second.longitude - first.longitude) * Math.PI / 180;

    double a =
        Math.Pow(Math.Sin(latDifference / 2), 2) +
        Math.Cos(lat1) * Math.Cos(lat2) *
        Math.Pow(Math.Sin(lonDifference / 2), 2);

    return earthRadius * 2 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
}
public List<SkillLocation> GroupRoundabouts(
    List<SkillLocation> locations)
{
    List<SkillLocation> uniqueLocations = new();

    foreach (SkillLocation location in locations)
    {
        if (location.SkillTypes.Contains("Roundabouts"))
        {
            bool alreadyExists = uniqueLocations.Any(existing =>
                existing.SkillTypes.Contains("Roundabouts") &&
                DistanceInMeters(existing, location) < 40);

            if (!alreadyExists)
            {
                uniqueLocations.Add(location);
            }
        }
        else
        {
            uniqueLocations.Add(location);
        }
    }

    return uniqueLocations;
}
}