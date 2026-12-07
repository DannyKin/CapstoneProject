using SQLite;

namespace Roadrunner;

public class LessonEvaluation
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public DateTime CompletedAt { get; set; }

    public int DurationMinutes { get; set; }

    public string Skills { get; set; } = "";

    public string Notes { get; set; } = "";

    public int NoteCount { get; set; }
}
