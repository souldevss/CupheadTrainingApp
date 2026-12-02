using System.Text.Json;
using System.Text.Json.Nodes;
using CupheadTrainingApp.Services;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    NativePreferences CurrentPreferences() => new(d.Language, d.Category, d.Light, comparisonCount, averageComparison);
    void ApplyPreferences(NativePreferences preferences)
    {
        preferences = NativeData.Normalize(preferences);
        d.Language = preferences.Language; d.Category = preferences.Category; d.Light = preferences.Light;
        comparisonCount = preferences.ComparisonCount; averageComparison = preferences.AverageComparison;
    }
    void SaveBackup(string path) => NativeData.WriteBackup(path, db, CurrentPreferences(), NativeData.AutomaticBackup(dataDir));
    void TryAutomaticBackup()
    {
        try { SaveBackup(NativeData.AutomaticBackup(dataDir)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { status = (d.Language == "pt-BR" ? "Falha no backup: " : "Backup failed: ") + ex.Message; Invalidate(); }
    }
    void Export()
    {
        using var dialog = new SaveFileDialog { Filter = "JSON backup|*.json", FileName = $"cuphead-training-backup-{DateTime.Now:yyyy-MM-dd}.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { SaveBackup(dialog.FileName); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { MessageBox.Show(this, ex.Message, Text); }
    }
    void Import()
    {
        using var dialog = new OpenFileDialog { Filter = "JSON backup|*.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var node = JsonNode.Parse(File.ReadAllText(dialog.FileName)); var data = node?["database"] ?? node;
            var payload = data?.Deserialize<RunDatabase.BackupPayload>(NativeData.JsonOptions);
            if (payload?.Attempts == null || payload.Deaths == null || data["attempts"] == null && data["Attempts"] == null) throw new InvalidDataException(d.Language == "pt-BR" ? "Este arquivo não é um backup de treino." : "Not a training backup.");
            string message = d.Language == "pt-BR" ? $"Importar {payload.Attempts.Count} runs e {payload.Deaths.Count} mortes? O histórico existente será mantido e duplicatas serão ignoradas." : $"Import {payload.Attempts.Count} runs and {payload.Deaths.Count} deaths? Existing history will be kept and duplicates skipped.";
            if (MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            db.ImportBackup(payload);
            if (NativeData.PreferencesFromBackup(node) is { } prefs) ApplyPreferences(prefs);
            NativeData.SavePreferences(dataDir, CurrentPreferences());
            bossName = null; view = "bosses"; scroll.Value = 0; RefreshStats(); TryAutomaticBackup();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        { MessageBox.Show(this, ex.Message, Text); }
    }
}
