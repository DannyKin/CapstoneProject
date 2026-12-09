# Roadrunner User Guide

## Setup

Use the .NET SDK version in global.json and a booted iOS simulator in Xcode.
Configure GoogleRoutes:ApiKey, GooglePlaces:ApiKey, and GoogleMaps:ApiKey in
the backend's local .NET user secrets. Obtain minnesota-expanded.db from
the team and place it in RoadrunnerBackend/MapData/.

From the repository root, start the backend with:

    dotnet run --project RoadrunnerBackend --urls http://localhost:5092

In a separate terminal, verify it is running:

    curl -fsS http://localhost:5092/health

Build the iOS simulator app with:

    dotnet build Roadrunner/Roadrunner.csproj -f net9.0-ios -r iossimulator-arm64

Install the built Roadrunner.app on your booted simulator with Xcode
or xcrun simctl.

## Run a lesson

1. Choose pickup and drop-off locations, lesson timing, and skills to practice.
2. Generate routes, compare the estimates, and tap **GO** on one route.
3. On the iOS Simulator, the map marker moves automatically and turn instructions update.
4. To add a stop, choose **Urgent** or **Along Route** and review the proposed route.
5. Tap **End Lesson** and confirm to stop navigation and see the lesson summary.