using System.Text.Json;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;
using Microsoft.Data.Sqlite;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void VerifyDataCompatibility()
    {
        string directory = Path.Combine(Path.GetTempPath(), "cuphead-data-check-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "training.db"), backup = NativeData.AutomaticBackup(directory);
        using (var sample = new RunDatabase(path))
            sample.InsertAttempt("Forest Follies", "test", true, 42, DateTime.UtcNow, "1-1");
        Check(NativeData.HistoryPath(directory, true) == path, "Native release must keep the production database path");
        string safety = Path.Combine(directory, "Backups", "training-before-native-v1.5.0.db");
        using (var copy = new RunDatabase(safety))
            Check(copy.GetCategoryStats("1-1")["Forest Follies"].Clears == 1, "Pre-native SQLite snapshot must retain clears");
        using (var sample = new RunDatabase(path))
        {
            sample.InsertDeath("Forest Follies", "test", DateTime.UtcNow, "1-1");
            NativeData.HistoryPath(directory, true);
            using (var copy = new RunDatabase(safety))
                Check(copy.GetCategoryStats("1-1")["Forest Follies"].Deaths == 0, "Safety snapshot must never be overwritten");
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            File.WriteAllText(backup, "{\"localStorage\":{\"cuphead-training-lang\":\"pt-BR\",\"cupheadLogCategory\":\"DLC:charge\",\"cupheadLightMode\":\"true\",\"cupheadTrainingComparison\":\"average\",\"cupheadTrainingAverageCount\":\"20\",\"custom-kept\":\"yes\"}}");
            var prefs = NativeData.ReadPreferences(directory);
            Check(prefs.Language == "pt-BR" && prefs.Category == "DLC:charge" && prefs.Light && prefs.AverageComparison && prefs.ComparisonCount == 20, "Migrate WebView settings from its automatic backup");
            NativeData.WriteBackup(backup, sample, prefs with
            {
                ComparisonCount = 50,
                AverageComparison = true
            }, backup);
            var roundtrip = JsonNode.Parse(File.ReadAllText(backup));
            Check(roundtrip["localStorage"]["custom-kept"].GetValue<string>() == "yes", "Retain previous backup settings");
            var restored = NativeData.PreferencesFromBackup(roundtrip);
            Check(restored.ComparisonCount == 50 && restored.AverageComparison, "Backup must retain native comparison preferences");
            var payload = roundtrip["database"].Deserialize<RunDatabase.BackupPayload>(NativeData.JsonOptions);
            Check(payload.Attempts.Count == 1 && payload.Deaths.Count == 1, "Backup must retain every outcome");
            sample.InsertAttempt("Forest Follies", "older-import", true, 90, DateTime.UtcNow.AddDays(-1), "1-1");
            var history = sample.GetCategoryActivity("1-1");
            Check(RecentClearAverage(history, "Forest Follies", 1) == 42 && RecentClearAverage(history, "Forest Follies", 3) == null,
                "Late imports must not displace newer clears or fill incomplete windows");
            NativeData.SavePreferences(directory, restored);
            Check(NativeData.ReadPreferences(directory) == restored, "Native preferences must round-trip");
            Check(NativeData.ParseBackup("{\"attempts\":[]}").Database.Attempts.Count == 0,
                "Standalone legacy backup objects remain supported");
            foreach (string invalid in new[] { "null", "[]", "{}", "{\"database\":[]}" })
            {
                try
                {
                    NativeData.ParseBackup(invalid);
                    throw new InvalidOperationException("A malformed backup container was accepted");
                }
                catch (InvalidDataException) { }
            }
            try
            {
                NativeData.ParseBackup("{\"database\":{\"attempts\":[]},\"nativePreferences\":{\"comparisonCount\":\"bad\"}}");
                throw new InvalidOperationException("Malformed backup settings were accepted");
            }
            catch (JsonException) { }
            File.Delete(Path.Combine(directory, "preferences.json"));
            File.WriteAllText(backup, "{\"nativePreferences\":{\"comparisonCount\":\"bad\"}}");
            Check(NativeData.ReadPreferences(directory) == new NativePreferences(),
                "Invalid saved backup settings must not crash startup");
        }
        SqliteConnection.ClearAllPools();
        // Only known temporary files created by this check are removed.
        foreach (string file in new[] { path, safety, backup, Path.Combine(directory, "preferences.json") })
            File.Delete(file);
    }
}
