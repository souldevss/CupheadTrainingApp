using System.Diagnostics;
using CupheadTrainingApp.Services;
using Microsoft.Data.Sqlite;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    TrackingStatus trackingStatus = new("host.waiting");

    void SetTrackingStatus(TrackingStatus next)
    {
        trackingStatus = next;
        string text = d.T(next.Key).Replace("{detail}", d.Name(next.Detail)).Replace("{time}", next.Time);
        if (status == text)
            return;
        status = text;
        Invalidate();
    }

    void ToggleWatching()
    {
        watching = !watching;
        if (!watching)
            tracker.Pause();
        livePaint.Stop();
        Invalidate();
    }

    void PollTracker()
    {
        if (watching && !smoke)
            tracker.Tick();
        if (db.Revision != revision)
            RefreshStats();
        var live = tracker.LiveAttempt;
        if (!watching || live == null || bossName != live.BossName || !(d.Category == live.CategoryKey || live.CategoryKey == "DLC:shared" && d.Category.StartsWith("DLC:", StringComparison.Ordinal)))
        {
            livePaint.Stop();
            return;
        }
        if (liveSeconds != live.Seconds)
        {
            liveSeconds = live.Seconds;
            liveStamp = Clock;
        }
        if (!livePaint.Enabled)
            livePaint.Start();
        InvalidateGraph();
    }

    void CloseSession(string path)
    {
        FinishPersonalBestEdit();
        try
        {
            if (!smoke)
                NativeData.SavePreferences(dataDir, CurrentPreferences());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(d.T("ui.save-preferences-failed") + Environment.NewLine + error.Message, Text);
        }
        finally
        {
            poll.Dispose();
            livePaint.Dispose();
            animation.Dispose();
            backup.Dispose();
            tracker.Dispose();
            db.Dispose();
            updateLifetime.Cancel();
            updateLifetime.Dispose();
            if (smoke)
            {
                SqliteConnection.ClearAllPools();
                try
                {
                    File.Delete(path);
                }
                catch (IOException) { }
            }
        }
    }
}
