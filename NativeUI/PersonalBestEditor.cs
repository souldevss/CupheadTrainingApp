using System.Globalization;
using System.Media;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    TextBox personalBestEditor;
    sealed class PersonalBestTextBox : TextBox
    {
        protected override bool IsInputKey(Keys keyData) =>
            (keyData & Keys.KeyCode) == Keys.Tab || base.IsInputKey(keyData);
    }
    readonly Dictionary<string,RectangleF> personalBestInputs = new();
    string editedBoss, editedCategory;
    bool settingPersonalBest;
    readonly SoundPlayer timeEntryLoop = new(Path.Combine(AppContext.BaseDirectory,"Assets/sfx/win_time_loop.wav"));
    readonly SoundPlayer timeEntryEnd = new(Path.Combine(AppContext.BaseDirectory,"Assets/sfx/win_time_loop_end.wav"));

    void EditPersonalBest(string name)
    {
        FinishPersonalBestEdit();
        if (personalBestEditor == null) {
            personalBestEditor = new PersonalBestTextBox { BorderStyle = BorderStyle.None, Visible = false, MaxLength = 16 };
            Controls.Add(personalBestEditor);
            personalBestEditor.TextChanged += (_, _) => SavePersonalBestEdit();
            personalBestEditor.LostFocus += (_, _) => FinishPersonalBestEdit();
            personalBestEditor.KeyDown += (_, e) => {
                if (e.KeyCode is not (Keys.Enter or Keys.Tab or Keys.Escape)) return;
                e.SuppressKeyPress = true;
                var names = d.Bosses.Select(b => Design.S(b,"name")).ToArray();
                int index = Array.IndexOf(names, editedBoss);
                bool next = e.KeyCode is Keys.Enter or Keys.Tab;
                int direction = e.Shift ? -1 : 1;
                FinishPersonalBestEdit();
                if (next && index >= 0) EditPersonalBest(names[(index+direction+names.Length)%names.Length]);
                else Focus();
            };
        }
        editedBoss = name;
        editedCategory = d.Category;
        settingPersonalBest = true;
        personalBestEditor.Text = Comparison(name) is double time ? Design.Time(time) : "";
        settingPersonalBest = false;
        Invalidate();
        PositionPersonalBestEditor(name,personalBestInputs[name]);
        personalBestEditor.Visible = true;
        personalBestEditor.BringToFront();
        personalBestEditor.Focus();
        personalBestEditor.SelectAll();
        PlayTimeEntrySound(timeEntryLoop, true);
    }

    static bool TryPersonalBest(string text, out double? seconds)
    {
        seconds = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        var parts = text.Trim().Replace(',','.').Split(':');
        if (parts.Length is < 1 or > 2 ||
            !double.TryParse(parts[^1],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out double tail))
            return false;
        int minutes = 0;
        if (parts.Length == 2 && (tail >= 60 || !int.TryParse(parts[0],NumberStyles.None,CultureInfo.InvariantCulture,out minutes)))
            return false;
        double total = minutes*60d+tail;
        if (!double.IsFinite(total) || total <= 0 || total > 86400) return false;
        seconds = total;
        return true;
    }

    void SavePersonalBestEdit()
    {
        if (settingPersonalBest || editedBoss == null) return;
        bool valid = TryPersonalBest(personalBestEditor.Text,out double? seconds);
        personalBestEditor.ForeColor = valid ? d.Ink : Color.IndianRed;
        if (!valid) return;
        try {
            db.SetPersonalBest(editedCategory,editedBoss,seconds);
            RefreshStats();
        } catch (Microsoft.Data.Sqlite.SqliteException) {
            personalBestEditor.ForeColor = Color.IndianRed;
        }
    }

    void FinishPersonalBestEdit()
    {
        if (editedBoss == null) return;
        editedBoss = editedCategory = null;
        personalBestEditor.Visible = false;
        if (!smoke) timeEntryLoop.Stop();
        PlayTimeEntrySound(timeEntryEnd, false);
        Invalidate();
    }

    void PositionPersonalBestEditor(string name, RectangleF rect)
    {
        if (editedBoss != name || editedCategory != d.Category || personalBestEditor == null) return;
        personalBestEditor.Font = FontAt(Math.Max(11,(int)Math.Round(16*zoom)));
        personalBestEditor.BackColor = d.Deep;
        personalBestEditor.Bounds = Rectangle.Round(new RectangleF((rect.X+4)*zoom,
            (rect.Y+4)*zoom-scroll.Value,76*zoom,24*zoom));
    }

    void PlayTimeEntrySound(SoundPlayer sound, bool loop)
    {
        if (smoke) return;
        try { if (loop) sound.PlayLooping(); else sound.Play(); }
        catch (Exception error) when (error is InvalidOperationException or IOException) { }
    }

    void VerifyPersonalBestEditing()
    {
        string name = Design.S(d.Bosses.First(),"name");
        bool previousComparison = averageComparison;
        averageComparison = false;
        using (var frame = CaptureClient()) { }
        var before = db.ExportBackup();
        EditPersonalBest(name);
        Check(personalBestEditor.Visible && personalBestEditor.Parent == this,"PB editor belongs to the Training row");
        personalBestEditor.Text = "0:10,25";
        Check(personalBests[name] == 10.25,"Inline PB accepts minutes and decimal comma");
        personalBestEditor.Text = "1:99";
        Check(personalBests[name] == 10.25,"Incomplete or invalid text preserves the last valid PB");
        personalBestEditor.Text = "";
        Check(!personalBests.ContainsKey(name),"Clearing the inline field removes its independent PB");
        FinishPersonalBestEdit();
        Check(!personalBestEditor.Visible && editedBoss == null,"Ending an edit hides the inline field");
        var after = db.ExportBackup();
        Check(before.Attempts.Count == after.Attempts.Count && before.Deaths.Count == after.Deaths.Count,
            "Inline edits do not create history");
        averageComparison = previousComparison;
        RefreshStats();
    }
}
