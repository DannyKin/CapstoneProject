public class LessonState
{
    public DateTimeOffset LessonEndTime { get; set; }

    public SkillLocation CurrentLocation { get; set; } = new();

    public SkillLocation DropOffLocation { get; set; } = new();

    public List<string> SelectedSkills { get; set; } = new();

    public Dictionary<string, double> CompletedPractice
    { get; set; } = new();

    public List<SkillLocation> RequiredStops
    { get; set; } = new();

    public bool FillTime { get; set; } = false;

    public double SafetyBufferMinutes { get; set; } = 5;
    public double GetRemainingMinutes()
    {
        return Math.Max(
            0,
            (LessonEndTime - DateTimeOffset.UtcNow).TotalMinutes
        );
    }
}