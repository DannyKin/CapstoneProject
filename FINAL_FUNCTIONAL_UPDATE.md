# Roadrunner | Final functional candidate (December 6, 2026)

**Install only on the current phone-preview version.** This is a source patch, not a compiled release. It was reconstructed from your uploaded backend source, team main archive, and subsequent patches, including the phone preview that you successfully compiled. Your local working tree may have changes not represented in those archives; inspect the diff and keep the backup. No .NET SDK, MAUI, Google credentials, or expanded road database is available in the authoring environment. New C# code has not been compiled or run there. XML and JS syntax checks are not substitutes for a build.

## What changed

- `POST /insert-stop` proposes a route that preserves the order of remaining intermediate waypoints. It uses one route matrix to compare insertion gaps, then two detailed routes (baseline and proposed) to verify travel time and skill estimates. It does not run discovery or greedy optimization. Existing roads may change between waypoints. An urgent stop is first; an along-route stop cannot displace a pending urgent stop. There is a 25-location matrix limit; unreachable or over-budget candidates return a reason without committing any state.
- Three minutes is the chosen small-detour threshold. A larger estimated detour, loss of a minimum, or meaningful reduction in useful practice triggers an explicit choice to keep the remaining waypoint order, replan practice, or cancel. Smaller feasible changes can be accepted automatically. Full replanning occurs only after permission. Provider errors leave the existing route in place; do not repeatedly retry quota errors.
- The app copies lesson settings, preserves the fixed original drop-off/deadline, and uses the simulated moving marker in the simulator or a recent accurate GPS fix on a phone. Progress review is optional; existing recorded amounts and pending stops are kept by default. Passing a waypoint does not verify student practice. Explicitly remove completed required stops before requesting a replan. An ambiguous tracker state requires confirmation before full replanning.
- Optional business/category search uses `POST /places/search` and Google Places Text Search (New). Choose from up to five named results, biased within a 12 km circle around the current position; the bias is not a radius guarantee. The chosen stop is transient lesson state, not automatically saved in SQLite. Street-address entry continues to work without a Places key. Google Maps attribution is shown in the limited-space selection UI; review provider terms and attribution before release.
- A pre-lesson **Prefer avoiding highways** switch passes the Google Compute Routes soft preference to detailed and final routes. Highway/Freeway practice conflicts with this option. Confirm before recalculating; a canceled or failed recalculation restores the old setting. DRIVE Route Matrix does not honor this modifier, so candidate estimates can differ from final driving estimates. This is not a no-highways guarantee.
- Navigation records its last leg; it pauses during editing, preserves the lesson deadline, and displays the upcoming waypoint when within about 500 m. The map clears old position state for new routes, uses the previously implemented recenter and whole-route controls, and keeps voice muted by default. No automatic rerouting or real-world driving certification.
- Shared `BuildPlannedRoute` maintains the same skill progress accounting for normal plans and stop insertions. Five new deterministic assertions cover cheapest gap, urgent locking, prior urgent locking, unreachable gap, and near-identical coordinates. 19 checks are expected (14 previous + 5 new), not yet executed for this batch.

## Backup and install (Mac)

Close unsaved edits in VS Code. Stop the backend/app with Ctrl+C. Download the ZIP to Downloads (adjust the filename if necessary). Inspect Git status first; **do not commit any secrets, generated database, or machine-specific backend address.**

```bash
cd ~/CapstoneProject
git status --short
unzip -l ~/Downloads/Roadrunner_Final_Functional_Update.zip
python3 - <<'PY'
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
src = Path.home()/'Downloads'/'Roadrunner_Final_Functional_Update.zip'
bak = Path.home()/'Desktop'/'Roadrunner_PreFinal_Backup.zip'
with ZipFile(src) as z, ZipFile(bak, 'w', ZIP_DEFLATED) as b:
    for name in z.namelist():
        p=Path(name)
        if p.is_file(): b.write(p, name)
print('Backed up replaced files to',bak)
PY
unzip -o ~/Downloads/Roadrunner_Final_Functional_Update.zip -d ~/CapstoneProject
dotnet build RoadrunnerBackend
dotnet run --project RoadrunnerBackend --no-build -- --self-test
dotnet build Roadrunner/Roadrunner.csproj -f net9.0-ios
```

Stop if either build or the self-tests fail. Do not start a second backend on the same port. If needed, `lsof -nP -iTCP:5092 -sTCP:LISTEN` identifies the existing listener. Stop only your Roadrunner server.

## Optional business search setup

Enable **Places API (New)** in the same Google Cloud project. Create a separate server-side API key restricted to Places API (New); configure server IP restrictions when available, use quotas and billing alerts. Never put the key in a WebView, source file, ZIP, or Git. From the project directory:

```bash
# This keeps the value out of the shell history; input is hidden in zsh.
read -s 'PLACES_KEY?New Places API key: '
echo
dotnet user-secrets set 'GooglePlaces:ApiKey' "$PLACES_KEY" --project RoadrunnerBackend
unset PLACES_KEY
```

Your existing `GoogleRoutes:ApiKey` and `GoogleMaps:ApiKey` must remain configured. Do not change your Map key to a server key. Places requests with names/addresses are billable. The feature is optional if you cannot configure it before the presentation. Reference: https://developers.google.com/maps/documentation/places/web-service/text-search ; https://developers.google.com/maps/documentation/places/web-service/policies .

## Restart and run

Terminal 1:
```bash
cd ~/CapstoneProject
dotnet run --project RoadrunnerBackend --no-build --urls http://localhost:5092
```

Terminal 2:
```bash
cd ~/CapstoneProject
xcrun simctl location booted set 44.6497,-93.2427
dotnet build Roadrunner/Roadrunner.csproj -t:Run -f net9.0-ios -p:_DeviceName=:v2:udid=20E98C1D-ED66-438B-81C0-AAECBF6D391A
```
If the simulator is not booted, open the existing iPhone 16 Pro simulator in Xcode first. Keep the original Xcode 16.4 toolchain. Physical iPhone testing was deferred because developer disk image mounting failed for the newer iPhone OS. Do not upgrade Xcode/macOS or MAUI just before the presentation.

## Regression test sequence (record actual outcomes)

1. Confirm 19 self-test PASS lines and both successful builds. Open `/health` and `/map`; verify map key authorization and map labels.
2. Start a 60-minute lesson at current simulator coordinates, same drop-off, Residential + Roundabouts. Verify selected route appears, GO starts timer, navigation moves, Recenter follows marker, dragging pauses following, Whole Route fits bounds, Recenter restores following; voice stays silent. Test returning from page only while parked/simulated; deadline must not reset.
3. Add a nearby street address on the planned path (Along route). Keep existing progress. Verify ordered pending waypoints stay, new stop appears, and original end time remains. Small detour may auto-accept; otherwise review the estimate. Do not assume the route is identical.
4. Add a farther destination: review detour and skill change. Cancel and compare route/timer; then try replan only if time permits. Test Urgent next stop and second Along route after it; verify urgent stays first. Try duplicate, invalid address, and over-budget stop. Confirm failures preserve old route. If quota errors occur, stop retrying until quota window clears.
5. Test business/category results (if enabled), confirm exact name/address, cancel, and add a selected result. Without key, verify clear error and street-address fallback. Test two businesses with similar names and do not use results as verified safe parking areas.
6. Before GO, toggle Prefer avoiding highways with Residential only; accept and cancel separately. Verify Highway/Freeway selection blocks the conflict. Google avoidance is not absolute; inspect estimated route, not just switch state.
7. Verify all eight skills with separate lessons as appropriate. Parking requires an instructor-approved address; estimates reserve 10 minutes for four planned maneuvers, not verified maneuvers. Validate separate drop-off, fixed time, Fill Time on/off, fewer than three alternatives, selected route, invalid input, saved locations, login/logout, note and end lesson summary. Save screenshots/logs and test cases. Avoid repeated requests; local ComputeRoutes guard remains 50/minute, detailed planning budget 40; Google matrix is a separate billable API.
8. After tests, review `git status --short` and `git diff`. Stage only intended project source files and this README, not secrets or MapData; coordinate merge with your group. Create UI-only polish branch only after a checkpoint and approved tests.

## Remaining limitations

A live phone route, background GPS/navigation, automatic off-route rerouting, remote authenticated HTTPS backend, distributed API quotas, automatic parking discovery, actual student practice measurement and persistent lesson session recovery are not production-ready. Only estimated driving skill coverage is computed. The planner is a heuristic, not a guarantee of optimal routes or legal/safe training locations. For a final academic demo, label the simulated location explicitly and do not claim physical-device validation. Review Google Routes/Places and OpenStreetMap terms, map attribution, privacy and security before real driving use. The backend is local HTTP development-only; do not expose it publicly. Instructor should interact with the prototype while parked or as a passenger.

## AI disclosure

This batch was drafted by ChatGPT against the reconstructed source. The authoring environment performed static file checks only. Student/team review, local compilation, offline checks, live regression tests, and any manual edits must be recorded honestly before submission. The original guided algorithms and team baseline are not claimed as entirely AI-generated; exact line-level authorship cannot be established from the archive alone. Preserve upstream license and notice files under `Roadrunner/ThirdParty/MapLibre`.
