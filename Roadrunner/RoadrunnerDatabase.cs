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
        await database.CreateTableAsync<AdminAccount>();
        await database.CreateTableAsync<LessonEvaluation>();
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


    public async Task<bool> CreateAdminAccount(
        string email, string password)
    {
        await InitializeDatabase();

        email = email.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(email) ||
            password.Length < 12)
            return false;

        var existing = await database!.Table<AdminAccount>()
            .FirstOrDefaultAsync(a => a.Email == email);

        if (existing != null)
            return false;

        string salt = PasswordHelper.GenerateSalt();

        var admin = new AdminAccount
        {
            Email = email,
            PasswordSalt = salt,
            PasswordHash = PasswordHelper.HashPassword(password, salt),
            Role = "Administrator"
        };

        await database.InsertAsync(admin);
        return true;
    }

    public async Task<bool> AuthenticateAdmin(
        string email, string password)
    {
        await InitializeDatabase();

        email = email.Trim().ToLowerInvariant();

        var admin = await database!.Table<AdminAccount>()
            .FirstOrDefaultAsync(a => a.Email == email);

        if (admin == null || admin.Role != "Administrator")
            return false;

        return PasswordHelper.VerifyPassword(
            password,
            admin.PasswordSalt,
            admin.PasswordHash);
    }


    public async Task<bool> AdminExists()
    {
        await InitializeDatabase();

        return await database!.Table<AdminAccount>()
            .Where(a => a.Role == "Administrator")
            .CountAsync() > 0;
    }


    public async Task SaveLessonEvaluation(LessonEvaluation evaluation)
    {
        await InitializeDatabase();
        await database!.InsertAsync(evaluation);
    }

    public async Task<List<LessonEvaluation>> GetLessonEvaluations()
    {
        await InitializeDatabase();

        return await database!.Table<LessonEvaluation>()
            .OrderByDescending(e => e.CompletedAt)
            .ToListAsync();
    }

    public async Task DeleteLessonEvaluation(int id)
    {
        await InitializeDatabase();
        await database!.DeleteAsync<LessonEvaluation>(id);
    }

}