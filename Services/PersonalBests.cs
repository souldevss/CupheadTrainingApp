using Microsoft.Data.Sqlite;

namespace CupheadTrainingApp.Services;

public sealed partial class RunDatabase
{
    public sealed record PersonalBest(string CategoryKey, string BossName, double TimeSeconds);

    static string PersonalBestCategory(string category, string boss) =>
        category.StartsWith("DLC:", StringComparison.Ordinal) && boss is "Forest Follies" or "Mausoleum"
            ? "DLC:shared" : category;

    public Dictionary<string, double> GetPersonalBests(string category)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT boss_name, time_seconds FROM personal_bests WHERE category_key = $category OR category_key = $shared;";
        command.Parameters.AddWithValue("$category", category);
        command.Parameters.AddWithValue("$shared", category.StartsWith("DLC:", StringComparison.Ordinal) ? "DLC:shared" : category);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string, double>();
        while (reader.Read()) result[reader.GetString(0)] = reader.GetDouble(1);
        return result;
    }

    public void SetPersonalBest(string category, string boss, double? seconds)
    {
        using var command = connection.CreateCommand();
        command.Parameters.AddWithValue("$category", PersonalBestCategory(NormalizeCategory(category, boss, ""), boss));
        command.Parameters.AddWithValue("$boss", boss);
        if (seconds.HasValue) {
            ValidateTime(seconds.Value);
            if (seconds.Value <= 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            command.CommandText = "INSERT INTO personal_bests VALUES ($category,$boss,$time) ON CONFLICT(category_key,boss_name) DO UPDATE SET time_seconds=excluded.time_seconds;";
            command.Parameters.AddWithValue("$time", seconds.Value);
        } else {
            command.CommandText = "DELETE FROM personal_bests WHERE category_key=$category AND boss_name=$boss;";
        }
        command.ExecuteNonQuery();
        Revision++;
    }

    void ExportPersonalBests(BackupPayload payload)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT category_key,boss_name,time_seconds FROM personal_bests ORDER BY category_key,boss_name;";
        using var reader = command.ExecuteReader();
        while (reader.Read()) payload.PersonalBests.Add(new(reader.GetString(0),reader.GetString(1),reader.GetDouble(2)));
    }

    int ImportPersonalBests(BackupPayload payload, SqliteTransaction transaction)
    {
        int inserted = 0;
        foreach (var best in payload.PersonalBests ?? []) {
            if (best == null || string.IsNullOrWhiteSpace(best.BossName))
                throw new ArgumentException("Backup contains an invalid personal best.");
            ValidateTime(best.TimeSeconds);
            if (best.TimeSeconds <= 0) throw new ArgumentException("Personal best must be positive.");
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = @"INSERT INTO personal_bests VALUES ($category,$boss,$time)
ON CONFLICT(category_key,boss_name) DO UPDATE SET time_seconds=MIN(time_seconds,excluded.time_seconds);";
            command.Parameters.AddWithValue("$category",PersonalBestCategory(NormalizeCategory(best.CategoryKey,best.BossName,""),best.BossName));
            command.Parameters.AddWithValue("$boss",best.BossName);
            command.Parameters.AddWithValue("$time",best.TimeSeconds);
            inserted += command.ExecuteNonQuery();
        }
        // Imported clears can improve a manual PB, just like newly recorded clears.
        using var improve = connection.CreateCommand();
        improve.Transaction = transaction;
        improve.CommandText = @"UPDATE personal_bests SET time_seconds=MIN(time_seconds,
COALESCE((SELECT MIN(a.time_seconds) FROM attempts a WHERE a.cleared=1 AND a.time_seconds>0
AND a.category_key=personal_bests.category_key AND a.boss_name=personal_bests.boss_name),time_seconds));";
        inserted += improve.ExecuteNonQuery();
        return inserted;
    }
}
