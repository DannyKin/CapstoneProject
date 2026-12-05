using System;
using System.Collections.Generic;
using System.Linq;

public class RouteGenerator
{
    public List<SkillLocation> SelectCandidates(
        List<SkillLocation> locations,
        List<string> selectedSkills,
        double startLatitude,
        double startLongitude)
    {
        List<SkillLocation> candidates = locations
            .Where(location =>
                selectedSkills.Any(skill =>
                    location.SkillTypes.Contains(skill)))
            .ToList();

        return candidates;
    }

    public Dictionary<string, double> InitializePlannedPractice(
        List<string> selectedSkills)
    {
        Dictionary<string, double> plannedPractice = new();

        foreach (string skill in selectedSkills)
        {
            plannedPractice.Add(skill, 0);
        }

        return plannedPractice;
    }

    public double CalculateRemainingPractice(
        double target,
        double planned)
    {
        return Math.Max(0, target - planned);
    }

    public double CalculateUsefulPractice(
        double remainingPractice,
        double availablePractice)
    {
        return Math.Min(remainingPractice, availablePractice);
    }

    public double CalculateInsertionCost(
        double timeToCandidate,
        double timeFromCandidate,
        double originalTravelTime,
        double practiceTime)
    {
        return timeToCandidate + timeFromCandidate
            + practiceTime - originalTravelTime;
    }

    public bool CanInsertCandidate(
        double lessonDuration,
        double currentRouteTime,
        double insertionCost,
        double safetyBuffer)
    {
        return currentRouteTime + insertionCost
            + safetyBuffer <= lessonDuration;
    }

    public double NormalizePractice(
        double usefulPractice,
        double target)
    {
        return usefulPractice / target;
    }

    public double CalculateCandidateScore(
        double usefulPractice,
        double insertionCost)
    {
        return usefulPractice / Math.Max(1, insertionCost);
    }

    public double EvaluateCandidate(
        double target,
        double planned,
        double availablePractice,
        double timeToCandidate,
        double timeFromCandidate,
        double originalTravelTime,
        double practiceTime,
        double lessonDuration,
        double currentRouteTime,
        double safetyBuffer)
    {
        double remainingPractice =
            CalculateRemainingPractice(target, planned);

        double usefulPractice =
            CalculateUsefulPractice(
                remainingPractice, availablePractice);

        double normalizedPractice =
            NormalizePractice(usefulPractice, target);

        double insertionCost = CalculateInsertionCost(
            timeToCandidate,
            timeFromCandidate,
            originalTravelTime,
            practiceTime);

        bool canInsert = CanInsertCandidate(
            lessonDuration,
            currentRouteTime,
            insertionCost,
            safetyBuffer);

        if (!canInsert)
        {
            return 0;
        }
        else
        {
            return CalculateCandidateScore(
                normalizedPractice, insertionCost);
        }
    }

    public RouteCandidate? FindBestCandidate(
        List<SkillLocation> candidates,
        List<SkillLocation> currentRoute,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
        Dictionary<string, SkillRequirements> requirements,
        Dictionary<string, double> plannedPractice,
        double lessonDuration,
        double currentRouteTime,
        double safetyBuffer)
    {
        double bestScore = 0;
        RouteCandidate? bestCandidate = null;

        // Evaluate every candidate location
        foreach (SkillLocation candidate in candidates)
        {
            // Evaluate every possible insertion position
            for (int i = 0; i < currentRoute.Count - 1; i++)
            {
                SkillLocation previousLocation = currentRoute[i];
                SkillLocation nextLocation = currentRoute[i + 1];

                // Retrieve route segments
                if (!routeSegments.TryGetValue(
                    (previousLocation, candidate),
                    out RouteSegment? segmentToCandidate))
                {
                    continue;
                }

                if (!routeSegments.TryGetValue(
                    (candidate, nextLocation),
                    out RouteSegment? segmentFromCandidate))
                {
                    continue;
                }

                if (!routeSegments.TryGetValue(
                    (previousLocation, nextLocation),
                    out RouteSegment? originalSegment))
                {
                    continue;
                }

                // Calculate additional lesson time
                double timeToCandidate =
                    segmentToCandidate.TravelMinutes;

                double timeFromCandidate =
                    segmentFromCandidate.TravelMinutes;

                double originalTravelTime =
                    originalSegment.TravelMinutes;

                double practiceTime = 0;

                double insertionCost = CalculateInsertionCost(
                    timeToCandidate,
                    timeFromCandidate,
                    originalTravelTime,
                    practiceTime);

                // Check whether the candidate fits
                if (!CanInsertCandidate(
                    lessonDuration,
                    currentRouteTime,
                    insertionCost,
                    safetyBuffer))
                {
                    continue;
                }

                // Determine practice provided by the candidate
                Dictionary<string, double> availablePractice = new();

                foreach (string skill in candidate.SkillTypes)
                {
                    if (!plannedPractice.ContainsKey(skill))
                    {
                        continue;
                    }

                    if (skill == "Roundabouts" || skill == "OneWays")
                    {
                        availablePractice[skill] = 1;
                    }
                }

                // Calculate freeway practice gained or lost
                if (plannedPractice.ContainsKey("Freeway"))
                {
                    double additionalFreewayMinutes =
                        segmentToCandidate.FreewayMinutes
                        + segmentFromCandidate.FreewayMinutes
                        - originalSegment.FreewayMinutes;

                    availablePractice["Freeway"] =
                        additionalFreewayMinutes;
                }

                // Calculate the combined benefit of all skills
                double totalBenefit = 0;

                foreach (string skill in availablePractice.Keys)
                {
                    double target = requirements[skill].Target;
                    double planned = plannedPractice[skill];
                    double addedPractice = availablePractice[skill];

                    if (target <= 0)
                    {
                        continue;
                    }

                    double beforePractice =
                        Math.Clamp(planned, 0, target);

                    double afterPractice =
                        Math.Clamp(planned + addedPractice, 0, target);

                    double normalizedBefore =
                        NormalizePractice(beforePractice, target);

                    double normalizedAfter =
                        NormalizePractice(afterPractice, target);

                    double skillBenefit =
                        normalizedAfter - normalizedBefore;

                    totalBenefit += skillBenefit;
                }

                // Calculate the overall candidate score
                double score = CalculateCandidateScore(
                    totalBenefit,
                    insertionCost);

                // Save the candidate if it has the best score
                if (score > bestScore)
                {
                    bestScore = score;

                    bestCandidate = new RouteCandidate
                    {
                        Location = candidate,
                        Score = score,
                        AvailablePractice = availablePractice,
                        InsertionCost = insertionCost,
                        InsertionIndex = i + 1
                    };
                }
            } // End insertion position loop

        } // End candidate loop

        return bestCandidate;

    } // End FindBestCandidate
    public List<SkillLocation> FilterCandidates(
    List<SkillLocation> candidates,
    List<string> selectedSkills,
    SkillLocation pickupLocation,
    SkillLocation dropOffLocation)
    {
        List<SkillLocation> filteredCandidates = new();

        Dictionary<string, int> candidateLimits = new()
        {
            ["Roundabouts"] = 6,
            ["OneWays"] = 8,
            ["Freeway"] = 5
        };

        double directDistance =
            DistanceInMeters(pickupLocation, dropOffLocation);

        foreach (string skill in selectedSkills)
        {
            int limit = candidateLimits.GetValueOrDefault(skill, 5);

            List<SkillLocation> skillCandidates = candidates
                .Where(candidate => candidate.SkillTypes.Contains(skill))
                .OrderBy(candidate =>
                    DistanceInMeters(pickupLocation, candidate)
                    + DistanceInMeters(candidate, dropOffLocation)
                    - directDistance)
                .Take(limit)
                .ToList();

            foreach (SkillLocation candidate in skillCandidates)
            {
                if (!filteredCandidates.Contains(candidate))
                {
                    filteredCandidates.Add(candidate);
                }
            }
        }

        return filteredCandidates;
    }

    public List<SkillLocation> GenerateLessonRoute(
    SkillLocation pickupLocation,
    SkillLocation dropOffLocation,
    List<SkillLocation> candidates,
    List<string> selectedSkills,
    Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
    Dictionary<string, SkillRequirements> requirements,
    double lessonDuration,
    double safetyBuffer)
{
    List<SkillLocation> currentRoute = new()
    {
        pickupLocation,
        dropOffLocation
    };

    candidates = new List<SkillLocation>(candidates);

    RouteSegment initialSegment =
        routeSegments[(pickupLocation, dropOffLocation)];

    double currentRouteTime = initialSegment.TravelMinutes;

    Dictionary<string, double> plannedPractice =
        InitializePlannedPractice(selectedSkills);

    if (plannedPractice.ContainsKey("Freeway"))
    {
        plannedPractice["Freeway"] = initialSegment.FreewayMinutes;
    }

    while (candidates.Count > 0)
    {
        RouteCandidate? bestCandidate = FindBestCandidate(
            candidates,
            currentRoute,
            routeSegments,
            requirements,
            plannedPractice,
            lessonDuration,
            currentRouteTime,
            safetyBuffer);

        if (bestCandidate == null)
        {
            break;
        }

        currentRoute.Insert(
            bestCandidate.InsertionIndex,
            bestCandidate.Location);

        candidates.Remove(bestCandidate.Location);

        currentRouteTime += bestCandidate.InsertionCost;

        foreach (string skill in bestCandidate.AvailablePractice.Keys)
        {
            plannedPractice[skill] +=
                bestCandidate.AvailablePractice[skill];

            Console.WriteLine(
                $"{skill}: Planned = {plannedPractice[skill]}, " +
                $"Target = {requirements[skill].Target}");
        }
    }

    return currentRoute;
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

    private double DistanceInMeters(
        SkillLocation first,
        SkillLocation second)
    {
        const double earthRadius = 6371000;

        double lat1 = first.latitude * Math.PI / 180;
        double lat2 = second.latitude * Math.PI / 180;

        double latDifference =
            (second.latitude - first.latitude) * Math.PI / 180;

        double lonDifference =
            (second.longitude - first.longitude) * Math.PI / 180;

        double a =
            Math.Pow(Math.Sin(latDifference / 2), 2) +
            Math.Cos(lat1) * Math.Cos(lat2) *
            Math.Pow(Math.Sin(lonDifference / 2), 2);

        return earthRadius * 2 *
            Math.Asin(Math.Min(1, Math.Sqrt(a)));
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