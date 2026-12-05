
namespace Roadrunner;

public class LessonSettings
{
    public string StartLocationType { get; set; } = "CurrentLocation";

    public string StartAddress { get; set; } = "";

    public bool SameAsStart { get; set; } = true;

    public string DropOffAddress { get; set; } = "";

    public int? DurationMinutes { get; set; }

    public TimeSpan? DropOffTime { get; set; }

    public List<string> AdditionalStops { get; set; } = new();

    public List<string> SelectedSkills { get; set; } = new();

    public double StartLatitude { get; set; }
    public double StartLongitude { get; set; }
}
