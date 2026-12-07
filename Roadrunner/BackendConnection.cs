namespace Roadrunner;

// Local development only. Change DeviceBaseUrl to your Mac's .local URL before a device build.
public static class BackendConnection
{
    public const string DeviceBaseUrl = "http://Elises-MacBook-Pro.local:5092";
    public static string BaseUrl => DeviceInfo.DeviceType == DeviceType.Virtual
        ? (DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:5092" : "http://localhost:5092")
        : !string.IsNullOrWhiteSpace(DeviceBaseUrl) ? DeviceBaseUrl.TrimEnd('/')
        : throw new InvalidOperationException("Configure the Mac backend address for physical-device testing.");
}
