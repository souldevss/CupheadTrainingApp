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
        d.Language = preferences.Language;
        d.Category = preferences.Category;
        d.Light = preferences.Light;
        comparisonCount = preferences.ComparisonCount;
        averageComparison = preferences.AverageComparison;
    }
    void SaveBackup(string path) => NativeData.WriteBackup(path, db, CurrentPreferences(), NativeData.AutomaticBackup(dataDir));
    void TryAutomaticBackup()
    {
        try
        {
            SaveBackup(NativeData.AutomaticBackup(dataDir));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            status = d.T("backup.write-failed") + " " + ex.Message;
            Invalidate();
        }
    }
    bool ExportBackup()
    {
        using var dialog = new SaveFileDialog { Filter = d.T("backup.file-filter"), FileName = $"cuphead-training-backup-{DateTime.Now:yyyy-MM-dd}.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return false;
        try
        {
            SaveBackup(dialog.FileName);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            MessageBox.Show(this, error.Message, Text);
            return false;
        }
    }
    void Export() => ExportBackup();

    void Import()
    {
        using var dialog = new OpenFileDialog { Filter = d.T("backup.file-filter") };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            var imported = NativeData.ParseBackup(File.ReadAllText(dialog.FileName));
            var payload = imported.Database;
            string message = d.T("backup.import-confirm").Replace("{runs}", payload.Attempts.Count.ToString()).Replace("{deaths}", payload.Deaths.Count.ToString());
            if (MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            db.ImportBackup(payload);
            if (imported.Preferences is { } prefs)
                ApplyPreferences(prefs);
            NativeData.SavePreferences(dataDir, CurrentPreferences());
            bossName = null;
            view = "bosses";
            scroll.Value = 0;
            RefreshStats();
            TryAutomaticBackup();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            MessageBox.Show(this, ex.Message, Text);
        }
    }
    void Backups(Graphics g, float x, float y, float w)
    {
        w = Math.Min(800, w);
        Box(g, new RectangleF(x, y, w, 220));
        Fill(g, d.Accent, new RectangleF(x + 14, y + 14, w - 28, 32));
        TextAt(g, d.T("info.backup-title"), x + 22, y + 17, w - 44, 20, d.Heading);
        TextAt(g, d.T("info.backup-description"), x + 18, y + 65, w - 36, 13, d.Muted);
        Button(g, d.T("info.export-all"), new RectangleF(x + 18, y + 110, 210, 35), Export);
        Button(g, d.T("info.import-backup"), new RectangleF(x + 242, y + 110, 210, 35), Import);
        TextAt(g, dataDir, x + 18, y + 167, w - 36, 12, d.Muted);
        contentHeight = y + 245;
    }
    void ClearAll()
    {
        if (MessageBox.Show(d.T("autolog.delete-all-confirm"), Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
            return;
        if (!ExportBackup())
            return;
        string word = d.T("autolog.delete-all-word");
        if (Prompt(d.T("autolog.delete-all-verify").Replace("{word}", word), "") == word && MessageBox.Show(d.T("autolog.delete-acknowledge"), Text, MessageBoxButtons.YesNo) == DialogResult.Yes)
        {
            db.ClearAttempts();
            RefreshStats();
        }
    }
    string Prompt(string label, string value)
    {
        using var f = new Form { Text = label, Size = new Size(480, 170), StartPosition = FormStartPosition.CenterParent };
        var input = new TextBox { Text = value, Dock = DockStyle.Top };
        var ok = new Button { Text = "OK", Dock = DockStyle.Bottom, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = d.T("ui.cancel"), Dock = DockStyle.Bottom, DialogResult = DialogResult.Cancel };
        f.Controls.Add(input);
        f.Controls.Add(cancel);
        f.CancelButton = cancel;
        f.Controls.Add(ok);
        f.AcceptButton = ok;
        return f.ShowDialog(this) == DialogResult.OK ? input.Text : null;
    }

}
