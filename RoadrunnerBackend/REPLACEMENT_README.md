# Roadrunner backend — testing batch

Source basis: the uploaded `RoadrunnerBackendSource.zip` after local checkpoint `6f3ef3e`. This package contains seven complete replacement C# files, two new C# files, and this guide. It does not replace your project file, map database, import scripts, API configuration, or MAUI frontend.

**Status: implementation supplied and reviewed against uploaded source; compilation and runtime tests must be run on your Mac.** The sandbox has no .NET SDK, Google credentials, or Minnesota database. No new live Google requests were made here. Do not present the new features as tested until they pass.

## Install (Mac terminal)

Save the downloaded ZIP as `~/Downloads/Roadrunner_Backend_Replacement.zip` (adjust the path if your browser saved it elsewhere). Close any unsaved edits to the affected files in VS Code before extracting.

```bash
cd ~/CapstoneProject
git status --short
unzip -l ~/Downloads/Roadrunner_Backend_Replacement.zip
unzip -o ~/Downloads/Roadrunner_Backend_Replacement.zip -d ~/CapstoneProject
dotnet build RoadrunnerBackend
```

The seven replaced files are `Program.cs`, `RouteGenerator.cs`, `RouteSegment.cs`, `FreewayAnalysisService.cs`, `FreewayAnalyzer.cs`, `LocalRoadService.cs`, and `GoogleRoutesService.cs`. New files: `LessonPlannerEndpoint.cs` and `PlannerSelfTests.cs`. There are no deletions. Git checkpoint `6f3ef3e` remains available; your untracked MapData and Scripts directories are not included or touched. Do not run `git reset --hard` or `git clean` to undo this batch.

## Test 1: offline checks

```bash
cd ~/CapstoneProject
dotnet run --project RoadrunnerBackend --no-build -- --self-test
```

Nine deterministic checks exercise weighted scoring, time boundaries, cached greedy insertion, urgent-stop locking, remaining requirements, directional matching and roundabout grouping. No network calls or map database are required. These checks have been authored but not executed in the sandbox.

## Test 2: start the backend (Terminal 1)

Stop the existing Roadrunner server with Control+C in its terminal. If you cannot locate it, inspect the listener first:

```bash
lsof -nP -iTCP:5092 -sTCP:LISTEN
```

If that listener is the old Roadrunner instance, stop it:

```bash
lsof -tiTCP:5092 -sTCP:LISTEN | xargs kill
cd ~/CapstoneProject
dotnet run --project RoadrunnerBackend --no-build --urls http://localhost:5092
```

If there was no listener, skip the kill command. Existing GoogleRoutes:ApiKey user-secrets configuration and MapData/minnesota-expanded.db remain in place.

## Test 3: route alternatives (Terminal 2)

```bash
curl -sS http://localhost:5092/health
curl -sS -X POST http://localhost:5092/route \
  -H 'Content-Type: application/json' \
  -d '{"StartLatitude":44.6497,"StartLongitude":-93.2427,"SameAsStart":true,"DurationMinutes":90,"FillTime":true,"SelectedSkills":["Residential","Highway","Roundabouts","OneWays"],"RouteOptions":3}' \
  -o /tmp/roadrunner-response.json
python3 - <<'PY'
import json
r=json.load(open('/tmp/roadrunner-response.json'))
if isinstance(r,dict) and 'routes' in r:
    print('Options:',len(r['routes']),'Detailed calls:',r['detailedRequestsUsed'],'Final calls:',r['finalRequestsUsed'])
    for o in r['routes']:
        print(o['id'],o['name'], 'recommended=',o['isRecommended'], 'seconds=',o['totalPlannedSeconds'])
        for s in o['skillProgress']:
            print(' ',s['skill'],s['planned'],s['unit'],'minimum met:',s['minimumMet'],'target met:',s['targetMet'])
    print('Warnings:',r['warnings'])
else: print(json.dumps(r,indent=2))
PY
```

Expected contract: one to three distinct nonempty options, with `recommendedRouteId`, `routes`, `warnings` and the previous flat route fields. Every option should satisfy `totalPlannedSeconds + safetyBufferMinutes*60 <= 90*60`. Minimums and targets are goals, not mandatory constraints. Route counts, practice estimates, and number of returned options depend on actual data and budget. Do not submit multiple live tests in rapid succession. The per-plan detail cap is 40; the final route cap is five; a process-wide rolling limit of 50 ComputeRoutes calls/minute leaves headroom below the previously observed project quota of 60. Other clients/processes can consume the same Google quota, so a 429 is still possible. Matrix requests are separate billable calls.

## Replan / resume contract

POST `/replan` or `/resume` with the same LessonRequest shape, but supply current coordinates, the original drop-off coordinates, `SameAsStart:false`, the original `LessonEndTime` as an ISO-8601 offset-aware string, completed practice (in catalog units), and only the outstanding required stops. The server recomputes remaining requirements using LessonState and returns alternatives. It does not store sessions or know which stops were completed; the MAUI client must track that information. For an urgent stop, add `UrgentStop` with latitude/longitude and LocationName; it is locked as the first intermediate waypoint. `AlongRouteStops` are mandatory but placed in cheapest available gaps after the urgent stop. `RequiredStops` retain their relative order. Identical stop coordinates are coalesced; stops coinciding with start/end require explicit handling by the instructor and are rejected rather than silently skipped. Deadline validation is against estimates, not a guarantee against traffic delays.

Example shape (substitute your actual current location and deadline; do not treat the example coordinates as a recommended practice location):

```json
{
  "StartLatitude": 44.6497,
  "StartLongitude": -93.2427,
  "SameAsStart": false,
  "DropOffLatitude": 44.6505,
  "DropOffLongitude": -93.244,
  "LessonEndTime": "2026-12-06T22:00:00-06:00",
  "SelectedSkills": ["Residential", "Highway"],
  "CompletedPractice": {"Residential": 6},
  "RequiredStops": [],
  "AlongRouteStops": [],
  "FillTime": true,
  "RouteOptions": 1
}
```

For tests use a future deadline relative to your own clock. `StartAddress`/`DropOffAddress` are retained for compatibility, but planning uses geocoded coordinates consistently. On initial `/route`, `DurationMinutes` or `LessonEndTime` is required; an initial duration-based deadline starts at the returned plan, while explicit deadlines remain fixed. The frontend must supply an actual deadline when using drop-off-time mode. Resume is a fresh replan, not restoration of an exact polyline or a persisted route.

## Parking

The existing SQLite importer stores road lines, not parking lots. Automatic parking discovery is **not implemented**. An instructor can provide `ParkingPracticeStops`, each with `Location` (a SkillLocation with latitude, longitude, LocationName), `Maneuvers` (1–20), and `PracticeMinutes` (positive, at most 60). Select Parking in `SelectedSkills`. The stop is required, dwell time is reserved from the lesson budget, and progress is flagged `isPlannedOnly:true` and `isMeasured:false`. No parking maneuvers are represented as verified actual driving practice. Instructors must choose legal, appropriate locations. Without an approved stop the route can still be returned for other skills, with a warning and unmet Parking objectives.

## What changed and what remains

- The original geometry math, greedy insertion, candidate ranking, round-robin filter and Fill Time methods remain. New scoring uses estimated maneuver counts alongside duration, rather than awarding one maneuver per visited waypoint. Segment caches are shared across alternatives within one request. Directional restrictions are preserved in ordinary-road matching.
- The existing Program endpoint's long orchestration was moved to `LessonPlannerEndpoint.cs`; flat response properties are kept for older clients. The new planner creates a balanced route and two focused attempts, with bounded alternative-pool searches if needed. It removes duplicate waypoint sequences and identical polylines. It recommends broad minimum coverage first, then normalized remaining minimum/target coverage. Weighted greedy scoring is approximate, not an optimality proof or guarantee of every minimum. Candidate search remains local to pickup and limited to ten optional candidates; some good locations may be excluded. The Fill Time phase still uses matrix-only detours; final route measurements and deadline validation are therefore essential.
- A local rate guard rejects excess requests, and optional alternative failures can preserve previously validated results. There is no distributed quota service or retry loop. Detailed route segment analysis estimates practice from OSM geometry and Google steps; parallel roads, short segments, missing tags and adjacent roundabouts can cause errors. The maneuver matcher detects turns onto a one-way road, not the student's lane choice. Practice totals may overlap. Road classification remains heuristic and does not independently establish a safe/legal practice opportunity. The expanded database is required for road-skill analysis; old online fallback is not used by the new planner.
- This is a backend testing batch, not a finished MAUI integration. Route selection UI, current position/lesson state tracking, recording completed practice, supplying approved parking stops, and wiring Urgent / Along Route / Resume actions need the MAUI source and device tests. A final C# reference for the complete app is pending that integration. No UI changes are in this ZIP.

## Source ownership / capstone notes

The geometric matching, insertion cost, greedy search, candidate filtering and Fill Time implementation were developed in the earlier guided sessions. This batch uses AI-assisted edits to reuse those implementations, combine measurements, add weighted alternatives, move endpoint orchestration into a service, add stateless replanning and explicit stop handling, and author local smoke tests. Report AI assistance accurately under your course's rules. Successful earlier tests do not validate the replacement batch.
