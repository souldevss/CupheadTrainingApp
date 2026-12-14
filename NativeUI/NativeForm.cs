using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Diagnostics;
using CupheadTrainingApp.Services;
using Microsoft.Data.Sqlite;
namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm : Form
{
    readonly Design d = new(); readonly RunDatabase db; readonly AttemptTracker tracker;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 100 }, animation = new() { Interval = 15 }, backup = new() { Interval = 600000 };
    readonly HScrollBar horizontal = new() { Dock = DockStyle.Bottom, SmallChange = 64, LargeChange = 300 };
    readonly System.Windows.Forms.Timer livePaint = new() { Interval = 33 };
    double liveSeconds, liveStamp;
    readonly VScrollBar scroll = new() { Dock = DockStyle.Right, SmallChange = 32, LargeChange = 400 };
    readonly System.Media.SoundPlayer clickSound = new(Path.Combine(AppContext.BaseDirectory, "Assets/sfx/category_select.wav"));
    readonly PrivateFontCollection fonts = new(); readonly Dictionary<string, Image> images = new(); readonly Dictionary<int, Font> fontCache = new();
    readonly List<(RectangleF Box, Action Click, string Tip, bool Caption)> hits = new();
    Dictionary<string, RunDatabase.BossStats> stats = new(); List<RunDatabase.ActivityRow> activity = new();
    string page = "training", view = "bosses", bossName, status = "Waiting for Cuphead…"; bool attempts, watching = true, averageLine, averageComparison; const int AttemptPageSize = 20; int recentLimit = AttemptPageSize, bossLimit = AttemptPageSize, comparisonCount = 10, bossSmoothing = 10, overallSmoothing = 1;
    int smoothing
    {
        get => bossName == null ? overallSmoothing : bossSmoothing; set
        {
            if (bossName == null)
                overallSmoothing = value;
            else
                bossSmoothing = value;
        }
    }
    long revision = -1;
    float contentHeight, zoom = 1, chartZoom = 1, chartOffset; Point mouse; RectangleF graphBox, sliderBox; Point dragStart; float panStart;
    GraphRenderKey? chartKey; bool graphPercent;
    string dataDir; readonly bool smoke; readonly string smokeDir;
    public NativeForm(string[] args)
    {
        smoke = args.Contains("--smoke") || args.Contains("--benchmark");
        smokeDir = Path.Combine(AppContext.BaseDirectory, "screenshots");
        dataDir = smoke ? Path.Combine(Path.GetTempPath(), "CupheadTrainingApp-check-" + Guid.NewGuid()) : RunDatabase.DataDirectory;
        Directory.CreateDirectory(dataDir);
        synchronousGraph = args.Contains("--smoke") || args.Contains("--benchmark");
        direct2DRequested = true;
        string path = smoke ? Path.Combine(Path.GetTempPath(), "cuphead-native-smoke-" + Guid.NewGuid() + ".db") : NativeData.HistoryPath(dataDir, true);
        db = new RunDatabase(path);
        tracker = new AttemptTracker(db);
        if (smoke)
            SeedSmokeHistory();
        else
            ApplyPreferences(NativeData.ReadPreferences(dataDir));
        fonts.AddFontFile(Path.Combine(AppContext.BaseDirectory, "Assets/fonts/cuphead-vogue-bold.ttf"));
        Text = d.T("page.title");
        SetTrackingStatus(trackingStatus);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(1366, 850);
        MinimumSize = new Size(820, 540);
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        scroll.Visible = false;
        horizontal.Visible = false;
        horizontal.Scroll += (_, _) => Invalidate();
        InitInteraction();
        InitWheel();
        InitPiano();
        scroll.Scroll += (_, _) => Invalidate();
        Resize += (_, _) => Invalidate();
        tracker.StatusChanged += SetTrackingStatus;
        tracker.AttemptLogged += _ => RefreshStats();
        tracker.DeathLogged += RefreshStats;
        poll.Tick += (_, _) => PollTracker();
        poll.Start();
        livePaint.Tick += (_, _) => InvalidateGraph();
        animation.Tick += (_, _) => { if (!AdvanceGraphMotion()) animation.Stop(); InvalidateGraph(); };
        backup.Tick += (_, _) => TryAutomaticBackup();
        if (!smoke)
            backup.Start();
        RefreshStats();
        FormClosed += (_, _) => CloseSession(path);
        if (!smoke)
            Shown += async (_, _) => { TryAutomaticBackup(); await CheckForUpdatesAsync(false); };
        if (smoke)
            VerifyLogic();
        if (args.Contains("--benchmark"))
            Shown += async (_, _) => await BenchmarkRenderer();
        else if (smoke)
            Shown += async (_, _) => await RunSmokeAsync();
    }
    public void ReleaseGraphics()
    {
        directClock?.Dispose();
        directRenderer?.Dispose();
        directOverlay?.Dispose();
        directWatcher?.Dispose();
        graphWorker?.Dispose();
        ReleaseCurveTweens();
        DisposeRasterCaches();
        sceneFrame?.Dispose();
        presentFrame?.Dispose();
        backgroundFrame?.Dispose();
        graphPixels?.Dispose();
        foreach (var image in images.Values)
            image?.Dispose();
        foreach (var font in fontCache.Values)
            font.Dispose();
        fonts.Dispose();
        clickSound.Dispose();
        timeEntryLoop.Dispose();
        timeEntryEnd.Dispose();
    }
    void RefreshStats()
    {
        RefreshWheelCategory();
        stats = db.GetCategoryStats(d.Category);
        personalBests = db.GetPersonalBests(d.Category);
        activity = db.GetCategoryActivity(d.Category);
        revision = db.Revision;
        chartKey = null;
        Invalidate();
    }
    RunDatabase.BossStats Stat(string name) => stats.GetValueOrDefault(name) ?? new();
    void OpenBoss(string name)
    {
        if (page == "log" && bossName == name)
            return;
        Navigate("log");
        bossName = name;
        bossLimit = AttemptPageSize;
        chartZoom = 1;
        chartOffset = 0;
        attempts = false;
    }

    void Navigate(string next)
    {
        FinishPersonalBestEdit();
        StopPiano();
        editingCount = false;
        graphBox = sliderBox = RectangleF.Empty;
        page = next;
        scroll.Value = 0;
        bossName = null;
        view = "bosses";
        chartKey = null;
        Invalidate();
    }

}
