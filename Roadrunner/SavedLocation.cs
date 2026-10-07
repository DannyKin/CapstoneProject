using SQLite;

namespace Roadrunner;

public class SavedLocation
{
    [PrimaryKey, AutoIncrement]
    public int LocationID { get; set; }

    public string LocationName { get; set; } = "";

    public string LocationAddress { get; set; } = "";

    public string LocationType { get; set; } = "";
}