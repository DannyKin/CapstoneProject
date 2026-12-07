# Roadrunner physical-iPhone preview

This is a development-only build. It uses foreground GPS on a physical phone and simulation in a simulator. Voice defaults off. Recenter follows the marker; Whole Route shows the full selected route. Dragging pauses following. Off-route or uncertain fixes pause guidance; no automatic rerouting or background navigation. Do not rely on this prototype for driving. Test as a passenger or while parked.

The backend is unauthenticated and HTTP-only: use a trusted private Wi-Fi network for a short test, never port-forward or publish it publicly. Phone and Mac must be on the same network and Mac awake. A secure authenticated HTTPS backend is required for use away from the Mac. Existing Google Routes display is on Google Maps; verify service terms for navigation use before distribution.

1. Unzip in CapstoneProject. Run `bash configure-phone-backend.sh`. Add the printed website referrer to the Maps JavaScript key (keep localhost). Do not remove restrictions.
2. Run `dotnet build RoadrunnerBackend` and `dotnet build Roadrunner/Roadrunner.csproj -f net9.0-ios`.
3. Run `dotnet run --project RoadrunnerBackend --no-build --urls http://0.0.0.0:5092` on trusted Wi-Fi only. Open the printed URL `/health` and `/map` in Safari on the phone. Allow local network access. Stop the backend when done.
4. Connect the iPhone by USB, trust the Mac, enable Developer Mode and use Xcode to configure development signing/provisioning for your actual device. `xcrun devicectl list devices` lists connected devices; `security find-identity -v -p codesigning` lists available certificates. Build with `dotnet build Roadrunner/Roadrunner.csproj -f net9.0-ios -p:RuntimeIdentifier=ios-arm64` once signing is set up; physical-device launch requires a compatible provisioning profile and actual UDID.
5. Test location permission, current pickup and same-as-start, route selection, stationary GPS marker, recenter, whole route, then movement as passenger only.

No new external libraries or changes to routing logic. Compile/runtime tests require Mac. Existing stop replanning and quota limitations remain. Do not commit machine-specific BackendConnection.cs address or credentials.
