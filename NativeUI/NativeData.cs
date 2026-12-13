using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed record NativePreferences(string Language = "en", string Category = "1-1", bool Light = false,
    int ComparisonCount = 10, bool AverageComparison = false);

internal static class NativeData
{
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };
    internal static string AutomaticBackup(string directory) => Path.Combine(directory, "Backups", "cuphead-training-auto-backup.json");

    internal static string HistoryPath(string directory, bool protectExisting)
    {
        string path = Path.Combine(directory, "training.db"), safety = Path.Combine(directory, "Backups", "training-before-native-v1.5.0.db");
        if (protectExisting && File.Exists(path) && !File.Exists(safety))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(safety));
            string temporary = safety + ".tmp";
            using (var source = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False"))
            using (var destination = new SqliteConnection($"Data Source={temporary};Pooling=False"))
            {
                source.Open();
                destination.Open();
                source.BackupDatabase(destination);
            }
            File.Move(temporary, safety, false);
        }
        return path;
    }
    internal static NativePreferences Normalize(NativePreferences prefs) => new(
        prefs.Language == "pt-BR" ? "pt-BR" : "en",
        prefs.Category is "1-1" or "legacy" or "DLC:lobber" or "DLC:charge" ? prefs.Category : "1-1",
        prefs.Light, Math.Clamp(prefs.ComparisonCount, 1, 10000), prefs.AverageComparison);
    internal static NativePreferences ReadPreferences(string directory)
    {
        var preferences = ReadObject(Path.Combine(directory, "preferences.json"));
        if (preferences != null)
            try
            {
                return Normalize(preferences.Deserialize<NativePreferences>(JsonOptions) ?? new());
            }
            catch (JsonException) { }
        try
        {
            return PreferencesFromBackup(ReadObject(AutomaticBackup(directory))) ?? new();
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { return new(); }
    }
    internal static NativePreferences PreferencesFromBackup(JsonNode backup)
    {
        if (backup is not JsonObject)
            return null;
        if (backup?["nativePreferences"] is JsonObject native)
            return Normalize(native.Deserialize<NativePreferences>(JsonOptions) ?? new());
        if (backup?["localStorage"] is not JsonObject storage)
            return null;
        int count = int.TryParse(Design.S(storage, "cupheadTrainingAverageCount"), out int value) && value > 0 ? value : 10;
        return Normalize(new(Design.S(storage, "cuphead-training-lang", "en"), Design.S(storage, "cupheadLogCategory", "1-1"), Design.S(storage, "cupheadLightMode") == "true",
            count, Design.S(storage, "cupheadTrainingComparison") == "average"));
    }

    internal sealed record ImportedBackup(RunDatabase.BackupPayload Database, NativePreferences Preferences);

    internal static ImportedBackup ParseBackup(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject root)
            throw new InvalidDataException("Backup must contain a JSON object.");
        var data = root["database"] ?? root;
        if (data is not JsonObject database ||
            !database.Any(property => property.Key.Equals("attempts", StringComparison.OrdinalIgnoreCase) && property.Value is JsonArray))
            throw new InvalidDataException("Backup is missing its attempt history.");
        var payload = database.Deserialize<RunDatabase.BackupPayload>(JsonOptions);
        if (payload?.Attempts == null || payload.Deaths == null)
            throw new InvalidDataException("Backup is missing attempt or death data.");
        // Parse settings before the caller changes history or preferences.
        return new(payload, PreferencesFromBackup(root));
    }
    static JsonObject ReadObject(string path)
    {
        try
        {
            return File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
    internal static void SavePreferences(string directory, NativePreferences prefs) =>
        WriteAtomic(Path.Combine(directory, "preferences.json"), JsonSerializer.Serialize(Normalize(prefs), JsonOptions));
    internal static void WriteBackup(string path, RunDatabase database, NativePreferences prefs, string previousBackup)
    {
        var storage = ReadObject(previousBackup)?["localStorage"]?.DeepClone() as JsonObject ?? new();
        prefs = Normalize(prefs);
        storage["cuphead-training-lang"] = prefs.Language;
        storage["cupheadLogCategory"] = prefs.Category;
        storage["cupheadTrainingComparison"] = prefs.AverageComparison ? "average" : "pb";
        storage["cupheadTrainingAverageCount"] = prefs.ComparisonCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        storage["cupheadSpeedrunCategory"] = prefs.Category.Split(':')[0];
        if (prefs.Category.StartsWith("DLC:"))
        {
            storage["cupheadDlcSubOption"] = prefs.Category[4..];
            storage["cupheadLogDlcSubOption"] = prefs.Category[4..];
        }
        storage["cupheadLightMode"] = prefs.Light ? "true" : "false";
        var payload = new
        {
            format = "cuphead-training-table-backup",
            version = 1,
            exportedAt = DateTime.UtcNow,
            nativePreferences = prefs,
            localStorage = storage,
            database = database.ExportBackup()
        };
        WriteAtomic(path, JsonSerializer.Serialize(payload, JsonOptions));
    }
    static void WriteAtomic(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }
}
