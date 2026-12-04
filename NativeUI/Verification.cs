using CupheadTrainingApp.Services;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm
{
    async Task VerifyWheelSpin()
    {
        void MeasureFunPaint(string name, Action<int> prepare) {
            using var bitmap = new Bitmap(ClientSize.Width, ClientSize.Height);
            using var graphics = Graphics.FromImage(bitmap);
            using var paint = new PaintEventArgs(graphics, ClientRectangle);
            int builds = sceneBuilds;
            double started = Clock;
            for (int i=0; i<32; i++) { prepare(i); OnPaint(paint); }
            File.AppendAllText(Path.Combine(smokeDir,"fun-paint.txt"),
                $"{name}: {(Clock-started)*1000/32:F2} ms/paint, {sceneBuilds-builds} scene rebuilds{Environment.NewLine}");
        }
        MeasureFunPaint("Stationary wheel", _ => {});
        VerifyWheelPortraits();
        SpinWheel();
        await Task.Delay(2500);
        int underPointer = (int)(((360 - wheelAngle) % 360) * wheelBosses.Length / 360);
        Check(!wheelTimer.Enabled && underPointer == wheelPick, "Wheel pointer must land on the selected boss");
        SwitchPiano(true);
        using (var keyboard = CaptureClient()) {
            keyboard.Save(Path.Combine(smokeDir, d.Light ? "light-piano.png" : "dark-piano.png"));
            foreach (var (key, index) in pianoKeys.Select((key, index) => (key, index))) {
                var center = new PointF(key.Left + key.Width / 2, key.Bottom - 5);
                Check(key.Width > 0 && PianoKeyAt(center) == index, "Piano note hit target mismatch");
            }
            Check(WhiteKeys.Length == 10 && Enumerable.Range(0, pianoKeys.Length).Select(Binding).Distinct().Count() == 17,
                "Expected ten white keys and seven black keys with distinct bindings");
            MouseEventArgs AtKey(int index) {
                var r = pianoKeys[index];
                return new(MouseButtons.Left, 1, (int)((r.Left+r.Width/2)*zoom),
                    (int)((r.Bottom-5)*zoom)-scroll.Value, 0);
            }
            OnMouseDown(AtKey(0));
            OnMouseMove(AtKey(1));
            Check(pianoDragging && mousePianoKey == 1, "Slide from white to black");
            OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, -5, -5, 0));
            Check(pianoDragging && mousePianoKey == -1 && !sounding.ContainsKey(-1), "Silence outside piano");
            OnMouseMove(AtKey(2));
            Check(mousePianoKey == 2, "Resume slide on reentry");
            OnMouseUp(AtKey(2));
            Check(!pianoDragging && !sounding.ContainsKey(-1), "Release mouse note at end of slide");
            if (!audioFailed) {
                MeasureFunPaint("Piano notes", i => { ReleasePiano(-1); PlayPiano(-1,i%17); });
                ReleasePiano(-1);
            }
        }
        SwitchPiano(false);
    }

    void VerifyWheelPortraits()
    {
        // Compare opaque sprite pixels against an upright reference at four points in a turn.
        var bounds = wheelBounds;
        double savedAngle = wheelAngle;
        try {
            wheelBounds = new RectangleF(0, 0, 512, 512);
            using var reference = new Bitmap(48, 48);
            using (var g = Graphics.FromImage(reference))
                ImageAt(g, d.Portrait(Design.S(wheelBosses[0], "name")), new RectangleF(0, 0, 48, 48));
            using var image = new Bitmap(512, 512);
            foreach (int quarter in new[] {0, 1, 2, 3}) {
                wheelAngle = 90 + quarter * 90 - 180d / wheelBosses.Length;
                using (var g = Graphics.FromImage(image)) PaintWheel(g);
                int cx = 256 + new[] {198, 0, -198, 0}[quarter];
                int cy = 256 + new[] {0, 198, 0, -198}[quarter];
                int matched = 0;
                for (int y = 0; y < 48; y++) for (int x = 0; x < 48; x++) {
                    var expected = reference.GetPixel(x, y);
                    if (expected.A != 255) continue;
                    Check(image.GetPixel(cx - 24 + x, cy - 24 + y).ToArgb() == expected.ToArgb(),
                        "A wheel portrait rotated away from its original orientation");
                    matched++;
                }
                Check(matched > 0, "Wheel orientation check needs a visible portrait");
            }
        } finally { wheelBounds = bounds; wheelAngle = savedAngle; }
    }

    void VerifyLogic()
    {
        VerifyReferenceMath();
        VerifyDataCompatibility();
        static void Assert(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        foreach (var cat in d.Root["categories"].AsArray()) foreach (var route in cat["subOptions"]?.AsArray() ?? new JsonArray(cat.DeepClone())) foreach (var isle in route["islands"].AsArray()) foreach (var boss in isle["levels"].AsArray())
                    {
                        var times = boss["times"].AsArray().Select(n => n.GetValue<double>()).ToArray(); Assert(times.Length == 19, "Rank threshold count"); Assert(times.Zip(times.Skip(1)).All(p => p.First <= p.Second), "Ranks must be ordered");
                    }
        Assert(Smooth(new double[] { 10, 20, 30, 40 }, 1).SequenceEqual(new double[] { 10, 20, 30, 40 }), "Unsmoothed graph");
        Assert(Smooth(new double[] { 10, 10, 10, 10 }, 2).All(t => t == 10), "Constant average");
        var before = db.ExportBackup(); var first = db.GetRecentActivity(1, d.Category).Single();
        if (first.IsDeath) db.DeleteDeath(first.Id); else db.DeleteAttempt(first.Id);
        db.ImportBackup(before); var after = db.ExportBackup(); Assert(before.Attempts.Count == after.Attempts.Count && before.Deaths.Count == after.Deaths.Count, "Delete and restore");
        string path = Path.Combine(Path.GetTempPath(), "native-roundtrip-" + Guid.NewGuid() + ".db");
        try { using var copy = new RunDatabase(path); copy.ImportBackup(before); copy.ImportBackup(before); var copied = copy.ExportBackup(); Assert(copied.Attempts.Count == before.Attempts.Count && copied.Deaths.Count == before.Deaths.Count, "Backup merge deduplication"); Assert(copy.GetTotalPlaytimeSeconds() == db.GetTotalPlaytimeSeconds(), "Backup playtime"); } finally { SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } }
        Assert(!GetType().Assembly.GetReferencedAssemblies().Any(a => a.Name.Contains("WebView")), "Must be native");
    }
}
