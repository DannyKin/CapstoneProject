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
    public double CalculatePracticeBenefit(
    double planned,
    double addedPractice,
    double minimum,
    double target)
    {
        if (target <= 0)
        {
            return 0;
        }

        double before = Math.Clamp(planned, 0, target);

        double after = Math.Clamp(
            planned + addedPractice, 0, target);

        double minimumBenefit = minimum > 0
            ? (Math.Min(after, minimum)
            - Math.Min(before, minimum)) / minimum
            : 0;

        double targetBenefit =
            (after - before) / target;

        return (minimumBenefit * 5) + targetBenefit;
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

    public async Task<RouteCandidate?> FindBestCandidateAsync(
        List<SkillLocation> candidates,
        List<SkillLocation> currentRoute,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
        Dictionary<string, SkillRequirements> requirements,
        Dictionary<string, double> plannedPractice,
        double lessonDuration,
        double currentRouteTime,
        double safetyBuffer,
        FreewayAnalysisService freewayAnalysisService,
        IReadOnlyDictionary<string, double>? skillWeights = null,
        int firstInsertionGap = 0)
    {
        double Weight(string skill) => skillWeights?.GetValueOrDefault(skill, 1.0) ?? 1.0;
        double bestScore = 0;
        RouteCandidate? bestCandidate = null;

        // Evaluate every candidate location
        foreach (SkillLocation candidate in candidates
    .OrderByDescending(candidate =>
        candidate.SkillTypes.Sum(skill =>
            requirements.ContainsKey(skill) &&
            plannedPractice.ContainsKey(skill)
                ? Weight(skill) * CalculatePracticeBenefit(
                    plannedPractice[skill],
                    requirements[skill].Minimum,
                    requirements[skill].Minimum,
                    requirements[skill].Target)
                : 0)))
        {
            if (currentRoute.Contains(candidate)) continue;
            // Evaluate every possible insertion position
            foreach (int i in Enumerable
    .Range(firstInsertionGap, currentRoute.Count - 1 - firstInsertionGap)
    .OrderBy(index =>
    {
        SkillLocation previous = currentRoute[index];
        SkillLocation next = currentRoute[index + 1];

        if (!routeSegments.TryGetValue(
                (previous, candidate), out var to) ||
            !routeSegments.TryGetValue(
                (candidate, next), out var from) ||
            !routeSegments.TryGetValue(
                (previous, next), out var original))
        {
            return double.PositiveInfinity;
        }

        return to.TravelMinutes
            + from.TravelMinutes
            - original.TravelMinutes;
    }))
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

                // Use actual estimated route practice, not waypoint labels.
                Dictionary<string, double> availablePractice = new();
                if (plannedPractice.Keys.Any(skill => skill != "Parking"))
                {
                    int requiredRequests = freewayAnalysisService.RequestsNeeded(
                        previousLocation, candidate, segmentToCandidate)
                        + freewayAnalysisService.RequestsNeeded(candidate, nextLocation, segmentFromCandidate)
                        + freewayAnalysisService.RequestsNeeded(previousLocation, nextLocation, originalSegment);
                    if (!freewayAnalysisService.CanAnalyzeSegments(requiredRequests))
                        continue;

                    var to = await freewayAnalysisService.GetPracticeAsync(
                        previousLocation, candidate, segmentToCandidate);
                    var from = await freewayAnalysisService.GetPracticeAsync(
                        candidate, nextLocation, segmentFromCandidate);
                    var original = await freewayAnalysisService.GetPracticeAsync(
                        previousLocation, nextLocation, originalSegment);
                    foreach (string skill in plannedPractice.Keys.Where(x => x != "Parking"))
                    {
                        availablePractice[skill] = to.GetValueOrDefault(skill, 0)
                            + from.GetValueOrDefault(skill, 0)
                            - original.GetValueOrDefault(skill, 0);
                    }
                }

                // Calculate the combined benefit of all skills
                // Calculate the combined benefit of all skills
                double totalBenefit = 0;

                foreach (string skill in availablePractice.Keys)
                {
                    double minimum = requirements[skill].Minimum;
                    double target = requirements[skill].Target;
                    double planned = plannedPractice[skill];
                    double addedPractice = availablePractice[skill];

                    totalBenefit += Weight(skill) * CalculatePracticeBenefit(
                        planned,
                        addedPractice,
                        minimum,
                        target);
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

    public List<SkillLocation> SelectDiverseCandidates(
        List<SkillLocation> sortedCandidates,
        int limit,
        double minimumDistance)
    {
        List<SkillLocation> selectedCandidates = new();

        foreach (SkillLocation candidate in sortedCandidates)
        {
            if (selectedCandidates.Count >= limit)
            {
                break;
            }

            bool farEnough = true;

            foreach (SkillLocation selected in selectedCandidates)
            {
                double distance =
                    DistanceInMeters(candidate, selected);

                if (distance < minimumDistance)
                {
                    farEnough = false;
                    break;
                }
            }

            if (farEnough)
            {
                selectedCandidates.Add(candidate);
            }
        }

        return selectedCandidates;
    }


    public List<SkillLocation> FilterCandidates(
        List<SkillLocation> candidates,
        List<string> selectedSkills,
        SkillLocation pickupLocation,
        SkillLocation dropOffLocation,
        int maximumCandidates = 23,
        bool includeDistantCandidates = false)
    {
        List<SkillLocation> filteredCandidates = new();

        if (maximumCandidates <= 0 || selectedSkills.Count == 0)
        {
            return filteredCandidates;
        }

        Dictionary<string, int> candidateLimits = new()
        {
            ["Roundabouts"] = 6,
            ["OneWays"] = 8,
            ["Freeway"] = 3
        };

        double directDistance =
            DistanceInMeters(pickupLocation, dropOffLocation);

        Dictionary<string, List<SkillLocation>> rankedCandidates = new();

        foreach (string skill in selectedSkills.Distinct())
        {
            int limit = candidateLimits.GetValueOrDefault(skill, 5);

            List<SkillLocation> skillCandidates = candidates
                .Where(candidate => candidate.SkillTypes.Contains(skill))
                .OrderBy(candidate =>
                    DistanceInMeters(pickupLocation, candidate)
                    + DistanceInMeters(candidate, dropOffLocation)
                    - directDistance)
                .ToList();

            double minimumDistance = skill switch
            {
                "Freeway" => 5000,
                "Highway" => 2500,
                "BackRoads" => 2500,
                "City" => 1500,
                "Residential" => 1500,
                "Roundabouts" => 100,
                "OneWays" => 200,
                _ => 100
            };

            var nearby = SelectDiverseCandidates(skillCandidates, limit, minimumDistance);
            if (includeDistantCandidates && nearby.Count >= 2)
            {
                // Interleave one farther location after the closest choice.
                // The route matrix and deadline still decide whether it is usable.
                var farther = skillCandidates.LastOrDefault(c => nearby.All(n =>
                    DistanceInMeters(c, n) >= minimumDistance));
                if (farther != null) nearby.Insert(1, farther);
            }
            skillCandidates = nearby;

            rankedCandidates[skill] = skillCandidates;
        }

        // Select candidates in rounds so each skill
        // gets an opportunity before adding more.
        int round = 0;

        while (filteredCandidates.Count < maximumCandidates)
        {
            bool candidatesRemain = false;

            foreach (var skill in rankedCandidates)
            {
                if (filteredCandidates.Count >= maximumCandidates)
                {
                    break;
                }

                if (round >= skill.Value.Count)
                {
                    continue;
                }

                candidatesRemain = true;

                SkillLocation candidate = skill.Value[round];

                if (!filteredCandidates.Contains(candidate))
                {
                    filteredCandidates.Add(candidate);
                }
            }

            if (!candidatesRemain)
            {
                break;
            }

            round++;
        }

        return filteredCandidates;
    }


    public double CalculateRouteTravelTime(
        List<SkillLocation> route,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments)
    {
        double totalTravelTime = 0;

        for (int i = 0; i < route.Count - 1; i++)
        {
            SkillLocation currentLocation = route[i];
            SkillLocation nextLocation = route[i + 1];

            if (!routeSegments.TryGetValue(
                (currentLocation, nextLocation),
                out RouteSegment? segment))
            {
                return double.PositiveInfinity;
            }

            totalTravelTime += segment.TravelMinutes;
        }

        return totalTravelTime;
    }


    public async Task<List<SkillLocation>> GenerateRemainingRouteAsync(
        LessonState lessonState,
        List<SkillLocation> candidates,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
        Dictionary<string, SkillRequirements> requirements,
        FreewayAnalysisService freewayAnalysisService)
    {
        double remainingMinutes =
            lessonState.GetRemainingMinutes();

        Dictionary<string, SkillRequirements> remainingRequirements =
            GetRemainingRequirements(lessonState, requirements);

        return await GenerateLessonRouteAsync(
            lessonState.CurrentLocation,
            lessonState.DropOffLocation,
            candidates,
            lessonState.SelectedSkills,
            routeSegments,
            remainingRequirements,
            remainingMinutes,
            lessonState.SafetyBufferMinutes,
            freewayAnalysisService,
            lessonState.RequiredStops,
            lessonState.FillTime);
    }


    public double FillRemainingTime(
        List<SkillLocation> currentRoute,
        List<SkillLocation> candidates,
        Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
        double lessonDuration,
        double currentRouteTime,
        double safetyBuffer,
        int firstInsertionGap = 0)
    {
        while (candidates.Count > 0)
        {
            SkillLocation? bestCandidate = null;
            int bestIndex = -1;
            double bestCost = 0;

            foreach (SkillLocation candidate in candidates)
            {
                if (currentRoute.Contains(candidate))
                {
                    continue;
                }

                for (int i = firstInsertionGap; i < currentRoute.Count - 1; i++)
                {
                    SkillLocation previous = currentRoute[i];
                    SkillLocation next = currentRoute[i + 1];

                    if (!routeSegments.TryGetValue(
                            (previous, candidate), out var to) ||
                        !routeSegments.TryGetValue(
                            (candidate, next), out var from) ||
                        !routeSegments.TryGetValue(
                            (previous, next), out var original))
                    {
                        continue;
                    }

                    double cost = CalculateInsertionCost(
                        to.TravelMinutes,
                        from.TravelMinutes,
                        original.TravelMinutes,
                        0);

                    if (cost > bestCost &&
                        CanInsertCandidate(
                            lessonDuration,
                            currentRouteTime,
                            cost,
                            safetyBuffer))
                    {
                        bestCandidate = candidate;
                        bestIndex = i + 1;
                        bestCost = cost;
                    }
                }
            }

            if (bestCandidate == null)
            {
                break;
            }

            currentRoute.Insert(bestIndex, bestCandidate);
            candidates.Remove(bestCandidate);

            currentRouteTime += bestCost;
        }

        return currentRouteTime;
    }

    public async Task<List<SkillLocation>> GenerateLessonRouteAsync(
    SkillLocation pickupLocation,
    SkillLocation dropOffLocation,
    List<SkillLocation> candidates,
    List<string> selectedSkills,
    Dictionary<(SkillLocation, SkillLocation), RouteSegment> routeSegments,
    Dictionary<string, SkillRequirements> requirements,
    double lessonDuration,
    double safetyBuffer,
    FreewayAnalysisService freewayAnalysisService,
    List<SkillLocation>? requiredStops = null,
    bool fillTime = false,
    IReadOnlyDictionary<string, double>? skillWeights = null,
    int firstInsertionGap = 0)
    {
        List<SkillLocation> currentRoute = new()
        {
            pickupLocation
        };

        if (requiredStops != null)
        {
            currentRoute.AddRange(requiredStops);
        }

        currentRoute.Add(dropOffLocation);

        candidates = new List<SkillLocation>(candidates);

        double currentRouteTime =
    CalculateRouteTravelTime(currentRoute, routeSegments);

        if (double.IsPositiveInfinity(currentRouteTime))
        {
            throw new InvalidOperationException(
                "Unable to reach all required locations.");
        }

        if (currentRouteTime + safetyBuffer > lessonDuration)
        {
            throw new InvalidOperationException(
                "Required locations exceed the lesson time budget.");
        }

        Dictionary<string, double> plannedPractice =
            InitializePlannedPractice(selectedSkills);

        // Measure the existing route, including required stops, before adding detours.
        if (plannedPractice.Keys.Any(skill => skill != "Parking"))
        {
            for (int i = 0; i < currentRoute.Count - 1; i++)
            {
                SkillLocation origin = currentRoute[i];
                SkillLocation destination = currentRoute[i + 1];
                RouteSegment segment = routeSegments[(origin, destination)];
                if (!freewayAnalysisService.CanAnalyzeSegments(
                    freewayAnalysisService.RequestsNeeded(origin, destination, segment)))
                {
                    // The base route is still feasible. Do not invent measurements.
                    // Optional Fill Time can still use matrix-only insertions.
                    if (fillTime)
                        FillRemainingTime(currentRoute, candidates, routeSegments,
                            lessonDuration, currentRouteTime, safetyBuffer, firstInsertionGap);
                    return currentRoute;
                }
                var practice = await freewayAnalysisService.GetPracticeAsync(origin, destination, segment);
                foreach (string skill in plannedPractice.Keys.ToList())
                    plannedPractice[skill] += practice.GetValueOrDefault(skill, 0);
            }
        }
        while (candidates.Count > 0)
        {

            RouteCandidate? bestCandidate = await FindBestCandidateAsync(
                candidates,
                currentRoute,
                routeSegments,
                requirements,
                plannedPractice,
                lessonDuration,
                currentRouteTime,
                safetyBuffer,
                freewayAnalysisService,
                skillWeights, firstInsertionGap);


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
        if (fillTime)
        {
            currentRouteTime = FillRemainingTime(
                currentRoute,
                candidates,
                routeSegments,
                lessonDuration,
                currentRouteTime,
                safetyBuffer, firstInsertionGap);
        }

        Console.WriteLine(
            $"Final planned route time: {currentRouteTime:F2} minutes");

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

    public Dictionary<string, SkillRequirements> GetRemainingRequirements(
        LessonState lessonState,
        Dictionary<string, SkillRequirements> requirements)
    {
        Dictionary<string, SkillRequirements> remainingRequirements = new();

        foreach (string skill in lessonState.SelectedSkills)
        {
            SkillRequirements original = requirements[skill];

            double completed =
                lessonState.CompletedPractice.GetValueOrDefault(skill, 0);

            double remainingMinimum =
                CalculateRemainingPractice(
                    original.Minimum, completed);

            double remainingTarget =
                CalculateRemainingPractice(
                    original.Target, completed);

            remainingRequirements.Add(skill, new SkillRequirements
            {
                SkillName = original.SkillName,
                Unit = original.Unit,
                Minimum = remainingMinimum,
                Target = remainingTarget
            });
        }

        return remainingRequirements;
    }


}