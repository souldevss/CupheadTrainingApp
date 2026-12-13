using CupheadTrainingApp.Services;
using Microsoft.Data.Sqlite;

namespace CupheadTrainingApp.Native;

internal static class DatabaseVerification
{
    public static void Run(Action<bool, string> check)
    {
        string path = Path.Combine(Path.GetTempPath(), "cuphead-database-audit-" + Guid.NewGuid() + ".db");
        try
        {
            using (var database = new RunDatabase(path))
            {
                void Reject(Action action)
                {
                    long revision = database.Revision;
                    try
                    {
                        action();
                        throw new InvalidOperationException("Invalid data was accepted");
                    }
                    catch (ArgumentException) { }
                    check(database.Revision == revision, "Rejected data must not change the database revision");
                }
                foreach (double time in new[] { double.NaN, double.PositiveInfinity, double.MaxValue, -1 })
                    Reject(() => database.InsertAttempt("Goopy Le Grande", "test", true, time, DateTime.UtcNow, "1-1"));

                RunDatabase.BackupAttempt Attempt(string timestamp, double time = 10) => new()
                {
                    BossName = "Goopy Le Grande",
                    SceneId = "test",
                    Cleared = true,
                    TimeSeconds = time,
                    RecordedAt = timestamp,
                    CategoryKey = "1-1"
                };
                var invalid = new RunDatabase.BackupPayload();
                invalid.Attempts.Add(Attempt("2026-01-01T00:00:00Z"));
                invalid.Attempts.Add(Attempt("not a date"));
                Reject(() => database.ImportBackup(invalid));
                check(database.GetCategoryActivity("1-1").Count == 0, "An invalid import must roll back earlier rows");
                invalid.Attempts[1] = Attempt("2026-01-01T00:00:00Z", double.NaN);
                Reject(() => database.ImportBackup(invalid));
                invalid.Attempts[1] = Attempt("2026-01-01T00:00:00Z");
                invalid.Attempts[1].CategoryKey = "unknown";
                Reject(() => database.ImportBackup(invalid));

                var backup = new RunDatabase.BackupPayload();
                backup.Attempts.Add(Attempt("2026-01-01T02:00:00+02:00"));
                database.ImportBackup(backup);
                backup.Attempts[0].RecordedAt = "2026-01-01T00:00:00Z";
                database.ImportBackup(backup);
                check(database.GetCategoryActivity("1-1").Count == 1, "Equivalent timestamps must deduplicate");
                backup.Attempts[0].Deaths = 2;
                database.ImportBackup(backup);
                database.ImportBackup(backup);
                check(database.GetCategoryStats("1-1")["Goopy Le Grande"].Deaths == 2,
                    "Old backup death totals must import immediately and only once");
                check(database.ExportBackup().Attempts.Single().Deaths == 0,
                    "Imported deaths must use the standalone event model");
                var repeatedDeaths = new RunDatabase.BackupPayload();
                repeatedDeaths.Deaths.Add(new()
                {
                    BossName = "The Devil",
                    SceneId = "test",
                    RecordedAt = "2026-01-01T00:00:00Z",
                    CategoryKey = "1-1"
                });
                repeatedDeaths.Deaths.Add(new()
                {
                    BossName = "The Devil",
                    SceneId = "test",
                    RecordedAt = "2026-01-01T00:00:00Z",
                    CategoryKey = "1-1"
                });
                database.ImportBackup(repeatedDeaths);
                database.ImportBackup(repeatedDeaths);
                check(database.GetCategoryStats("1-1")["The Devil"].Deaths == 2,
                    "Distinct deaths with identical timestamps must survive repeated imports");
                database.InsertDeath("Goopy Le Grande", "test", DateTime.UtcNow, "legacy");
                database.ClearAttempts();
                check(database.ExportBackup().Attempts.Count == 0 && database.ExportBackup().Deaths.Count == 0,
                    "Clear history removes attempts and deaths together");
            }

            // Recreate an old row carrying two deaths in an explicitly tagged Legacy category.
            using (var connection = new SqliteConnection($"Data Source={path}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "INSERT INTO attempts (boss_name,scene_id,cleared,time_seconds,deaths,recorded_at,category_key) VALUES ('Goopy Le Grande','test',1,10,2,'2026-01-01T00:00:00Z','legacy');";
                command.ExecuteNonQuery();
            }
            using (var migrated = new RunDatabase(path))
                check(migrated.GetCategoryStats("legacy")["Goopy Le Grande"].Deaths == 2,
                    "Legacy death migration must retain its category");
            using (var reopened = new RunDatabase(path))
                check(reopened.GetCategoryStats("legacy")["Goopy Le Grande"].Deaths == 2,
                    "Reopening must not migrate deaths twice");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }
}
