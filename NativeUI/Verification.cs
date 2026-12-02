using CupheadTrainingApp.Services;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
namespace CupheadTrainingApp.Native;
internal sealed partial class NativeForm
{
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
