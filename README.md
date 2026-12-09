# Roadrunner

Roadrunner is a .NET MAUI app for driving instructors. It generates lesson
routes based on pickup and drop-off locations, the available lesson time,
and the driving skills the student needs to practice. The app communicates
with an ASP.NET Core backend that uses Google routing services and local
road data to plan routes and estimate skill coverage.

## Development environment

| Component | Version or target |
| --- | --- |
| macOS | 15.6.1 |
| Xcode | 16.4 (build 16F6) |
| .NET SDK | 9.0.318 |
| .NET workload set | 9.0.305 |
| iOS app target | `net9.0-ios` |
| Backend target | `net9.0` |
| Simulator available on the development Mac | iPhone 16 Pro, iOS 18.6 |

The SDK and workload versions are pinned in `global.json`.

## Running the Roadrunner demo

### Set up the backend

Configure `GoogleRoutes:ApiKey`, `GooglePlaces:ApiKey`, and
`GoogleMaps:ApiKey` using local .NET user secrets. Obtain
`minnesota-expanded.db` from the team and place it in
`RoadrunnerBackend/MapData/`. The database is distributed separately.

From the repository root, start the backend and leave it running:

    dotnet run --project RoadrunnerBackend --urls http://localhost:5092

In a second terminal, check that it responds:

    curl -fsS http://localhost:5092/health

### Launch the iOS app

Open Simulator and boot the iPhone simulator you want to use. With one
simulator booted, run the following from the repository root:

    dotnet build Roadrunner/Roadrunner.csproj -f net9.0-ios -r iossimulator-arm64 &&
    APP="Roadrunner/bin/Debug/net9.0-ios/iossimulator-arm64/Roadrunner.app" &&
    APP_ID="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist")" &&
    xcrun simctl install booted "$APP" &&
    xcrun simctl launch booted "$APP_ID"

### Plan and preview a lesson

1. Choose the pickup and drop-off locations.
2. Set the lesson duration or drop-off time and select the skills to practice.
3. Generate route options and tap **GO** on the route you want.
4. In the simulator, the marker moves along the route and the turn instructions
   update as the lesson progresses.
5. Tap **End Lesson** to stop the simulation and view the lesson summary.

For testing on a physical iPhone, see [Phone test setup](PHONE_TEST_README.md).

## AI use and third-party attribution

I used ChatGPT to generate and revise code for the Google Routes and route
matrix integrations and to adapt and integrate third-party navigation code.
I also used it to work through route-planning logic, troubleshoot errors, and
document the project.

Roadrunner reuses navigation components from
TechIdiots-LLC/MaplibreNativeRouting. See the included
[MIT license](Roadrunner/ThirdParty/MapLibre/LICENSE) and
[upstream notices](Roadrunner/ThirdParty/MapLibre/NOTICE.md).