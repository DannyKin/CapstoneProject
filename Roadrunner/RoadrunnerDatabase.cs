using SQLite;

namespace Roadrunner;

public class RoadrunnerDatabase
{
    private SQLiteAsyncConnection? database;

    public async Task InitializeDatabase()
    {
        if (database != null)
        {
            return;
        }

        string databasePath = Path.Combine(
            FileSystem.AppDataDirectory,
            "roadrunner.db"
        );

        database = new SQLiteAsyncConnection(databasePath);

        await database.CreateTableAsync<SavedLocation>();
    }
    public async Task SaveLocation(SavedLocation location)
    {
        await InitializeDatabase();

        await database!.InsertAsync(location);
    }
    public async Task<List<SavedLocation>> getSavedLocations()
    {
        await InitializeDatabase();
        return await database!.Table<SavedLocation>().ToListAsync();
    }
    public async Task deleteSavedLocations(int locationID)
    {
        await InitializeDatabase();
        await database!.DeleteAsync<SavedLocation>(locationID);

    }

}
