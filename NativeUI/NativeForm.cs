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
#if NATIVE_PRODUCTION
    static readonly bool ProductionBuild = true;
#else
    static readonly bool ProductionBuild = false;
#endif
    readonly Design d = new(); readonly RunDatabase db; readonly AttemptTracker tracker;
    readonly System.Windows.Forms.Timer poll = new() { Interval = 100 }, animation = new() { Interval = 15 }, backup = new() { Interval = 600000 };
    readonly HScrollBar horizontal = new() { Dock = DockStyle.Bottom, SmallChange = 64, LargeChange = 300 };
    readonly System.Windows.Forms.Timer livePaint = new() { Interval = 33 };
    double liveSeconds, liveStamp;
    readonly VScrollBar scroll = new() { Dock = DockStyle.Right, SmallChange = 32, LargeChange = 400 };
    readonly System.Media.SoundPlayer clickSound = new(Path.Combine(AppContext.BaseDirectory, "Web/assets/sfx/category_select.wav"));
    readonly PrivateFontCollection fonts = new(); readonly Dictionary<string, Image> images = new(); readonly Dictionary<int, Font> fontCache = new();
    readonly List<(RectangleF Box, Action Click, string Tip, bool Caption)> hits = new();
    Dictionary<string, RunDatabase.BossStats> stats = new(); List<RunDatabase.ActivityRow> activity = new();
    string page = "training", view = "bosses", bossName, status = "Waiting for Cuphead…"; bool attempts, watching = true, averageLine, averageComparison; const int AttemptPageSize = 20; int recentLimit = AttemptPageSize, bossLimit = AttemptPageSize, comparisonCount = 10, bossSmoothing=10, overallSmoothing=1;
    int smoothing {get=>bossName==null?overallSmoothing:bossSmoothing;set{if(bossName==null)overallSmoothing=value;else bossSmoothing=value;}} long revision = -1;
    float contentHeight, zoom = 1, chartZoom = 1, chartOffset; Point mouse; RectangleF graphBox, sliderBox; bool drag, sliderDrag; Point dragStart; float panStart;
    string chartKey = ""; bool graphPercent;
    string dataDir; readonly bool smoke; readonly string smokeDir;
    public NativeForm(string[] args)
    {
        smoke = args.Contains("--smoke")||args.Contains("--benchmark")||args.Contains("--compare"); smokeDir = Path.Combine(AppContext.BaseDirectory, "screenshots"); dataDir = smoke ? Path.Combine(Path.GetTempPath(), "CupheadTrainingApp-check-" + Guid.NewGuid()) : ProductionBuild ? RunDatabase.DataDirectory : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CupheadTrainingApp-NativeTest"); Directory.CreateDirectory(dataDir);
        synchronousGraph=args.Contains("--smoke")||args.Contains("--benchmark");
        direct2DRequested=ProductionBuild||args.Contains("--direct2d");
#if DIRECT2D_PREVIEW
        direct2DRequested=true;
#endif
        string path = smoke ? Path.Combine(Path.GetTempPath(), "cuphead-native-smoke-" + Guid.NewGuid() + ".db") : NativeData.HistoryPath(dataDir, ProductionBuild);
        if (!smoke && !ProductionBuild && !File.Exists(path) && File.Exists(Path.Combine(RunDatabase.DataDirectory, "training.db"))) { using var source = new SqliteConnection($"Data Source={Path.Combine(RunDatabase.DataDirectory, "training.db")};Mode=ReadOnly"); using var dest = new SqliteConnection($"Data Source={path}"); source.Open(); dest.Open(); source.BackupDatabase(dest); }
        db = new RunDatabase(path); tracker = new AttemptTracker(db);
        if(args.Contains("--compare")) SeedComparison(path);
        else if (smoke) { int k = 0; foreach (var boss in d.Bosses) { for (int i = 0; i < 65; i++) { double seconds = Design.N(boss, "fRankTime") * (.95 - .003 * i) + Math.Sin(i) * 2; db.InsertAttempt(Design.S(boss, "name"), "native-test", true, seconds, DateTime.UtcNow.AddMinutes(-3000 + k++), "1-1"); if (i % 4 == 0) db.InsertDeath(Design.S(boss, "name"), "native-test", DateTime.UtcNow.AddMinutes(-3000 + k++), "1-1"); } } }
        else ApplyPreferences(NativeData.ReadPreferences(dataDir));
        fonts.AddFontFile(Path.Combine(AppContext.BaseDirectory, "Web/assets/fonts/cuphead-vogue-bold.ttf"));
        Text = ProductionBuild?(d.Language=="pt-BR"?"App de treino de Cuphead":"Cuphead Training App"):direct2DRequested?"Cuphead Training App — Direct2D test":"Cuphead Training App — Native C# test"; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); ClientSize = new Size(1366, 850); MinimumSize = new Size(820, 540);KeyPreview=true; StartPosition = FormStartPosition.CenterScreen; DoubleBuffered = true; AutoScaleMode = AutoScaleMode.Dpi; scroll.Visible=false;horizontal.Visible=false; horizontal.Scroll += (_, _) => Invalidate();
        InitInteraction();InitWheel();InitPiano();scroll.Scroll += (_, _) => Invalidate(); Resize += (_, _) => Invalidate();
        tracker.StatusChanged += s => { if (status != s) { status = s; Invalidate(); } }; tracker.AttemptLogged += _ => RefreshStats(); tracker.DeathLogged += RefreshStats; tracker.VersionWarning += s => { status = s; Invalidate(); };
        poll.Tick += (_, _) => { if (watching && !smoke) tracker.Tick(); if (db.Revision != revision) RefreshStats(); if (tracker.LiveAttempt != null && bossName == tracker.LiveAttempt.BossName) { if (liveSeconds != tracker.LiveAttempt.Seconds) { liveSeconds = tracker.LiveAttempt.Seconds; liveStamp = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } if (!livePaint.Enabled) livePaint.Start(); InvalidateGraph(); } else livePaint.Stop(); }; poll.Start(); livePaint.Tick += (_, _) => InvalidateGraph();
        animation.Tick += (_, _) => { if (!AdvanceGraphMotion()) animation.Stop(); InvalidateGraph(); };
        backup.Tick += (_, _) => TryAutomaticBackup(); if (!smoke) backup.Start(); RefreshStats();
        FormClosed += (_, _) => { poll.Dispose(); livePaint.Dispose(); animation.Dispose(); backup.Dispose(); tracker.Dispose(); db.Dispose(); updateLifetime.Cancel(); if (!smoke) NativeData.SavePreferences(dataDir, CurrentPreferences()); else { SqliteConnection.ClearAllPools(); try { File.Delete(path); } catch (IOException) { } } };
        if (!smoke) Shown += async (_,_) => { TryAutomaticBackup(); await CheckForUpdatesAsync(false); };
        if (smoke&&!args.Contains("--compare")) VerifyLogic();
        if(args.Contains("--compare")) RegisterComparison(args);
        else if(args.Contains("--benchmark"))Shown+=async (_,_)=>await BenchmarkRenderer();
        else if (smoke) Shown += async (_, _) => { await Task.Delay(100); Directory.CreateDirectory(smokeDir); foreach (bool light in new[] { false, true }) foreach (string p in new[] { "training", "table", "bosses", "detail", "overall", "comparison", "backups", "info", "fun" }) { d.Light = light; page = p is "bosses" or "detail" or "overall" or "comparison" ? "log" : p; view = p == "detail" ? "bosses" : p; bossName = p == "detail" ? Design.S(d.Bosses.First(), "name") : null; chartKey = "";  Invalidate(); await Task.Delay(350); using(var primed=CaptureClient()){}if(p is not "bosses" and not "table")Check(VerticalMaximum==0,$"Unexpected scrollbar on {p}: {VerticalMaximum}");if(p=="detail"&&!light){VerifyHoverAndMotion();VerifyFastRenderer();}if(p=="fun") await VerifyWheelSpin();using var image = CaptureClient(); image.Save(Path.Combine(smokeDir, $"{(light ? "light" : "dark")}-{p}.png")); } File.WriteAllText(Path.Combine(smokeDir, "result.txt"), $"PASS: {stats.Count} bosses, {activity.Count} outcomes, 18 screenshots; 12 original averaging cases; hover, scrollbar, cached rendering and interrupted animation checks passed; no WebView."); Close(); };
    }
    partial void SeedComparison(string path);
    partial void RegisterComparison(string[] args);
    public void ReleaseGraphics() { directClock?.Dispose();directRenderer?.Dispose();directOverlay?.Dispose();directWatcher?.Dispose();graphWorker?.Dispose();ReleaseCurveTweens();DisposeRasterCaches(); sceneFrame?.Dispose();presentFrame?.Dispose();backgroundFrame?.Dispose();graphPixels?.Dispose(); foreach (var image in images.Values) image?.Dispose(); foreach (var font in fontCache.Values) font.Dispose(); fonts.Dispose(); clickSound.Dispose(); }
    void RefreshStats() { stats = db.GetCategoryStats(d.Category); activity = db.GetCategoryActivity(d.Category); revision = db.Revision; chartKey = ""; Invalidate(); }
    RunDatabase.BossStats Stat(string name) => stats.GetValueOrDefault(name) ?? new();
    void OpenBoss(string name)
    {
        if (page == "log" && bossName == name) return;
        Navigate("log");
        bossName = name;
        bossLimit = AttemptPageSize;
        chartZoom = 1;
        chartOffset = 0;
        attempts = false;
    }

    void Navigate(string next) { StopPiano(); graphBox = sliderBox = RectangleF.Empty; page = next; scroll.Value = 0; bossName = null; view = "bosses"; chartKey = ""; Invalidate(); }
    Font FontAt(int size) { if (!fontCache.TryGetValue(size, out var f)) fontCache[size] = f = new Font(fonts.Families[0], size, FontStyle.Regular, GraphicsUnit.Pixel); return f; }
    Image Asset(string path) { if (string.IsNullOrEmpty(path) || path.StartsWith("http")) return null; path = Path.Combine(AppContext.BaseDirectory, "Web", Uri.UnescapeDataString(path)); if (!images.TryGetValue(path, out var im)) { try { using var source = Image.FromFile(path); im = new Bitmap(source); } catch (ArgumentException) { im = null; } catch (FileNotFoundException) { im = null; } images[path] = im; } return im; }
    void TextAt(Graphics g, string text, float x, float y, float width, int size, Color? color = null, bool center = false) { while (size > 11 && g.MeasureString(text,FontAt(size),PointF.Empty,StringFormat.GenericTypographic).Width > width) size--; using var b = new SolidBrush(color ?? d.Ink); using var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = center ? StringAlignment.Center : StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap }; g.DrawString(text, FontAt(size), b, new RectangleF(x, y, width, size * 1.7f), format); }
    void Fill(Graphics g, Color color, RectangleF r) { using var b = new SolidBrush(color); g.FillRectangle(b, r); }
    void Line(Graphics g, Color color, float x, float y, float x2, float y2, float width = 1) { using var p = new Pen(color, width); g.DrawLine(p, x, y, x2, y2); }
    void Box(Graphics g, RectangleF r, Color? color = null,float borderWidth=1,float shadow=3) { Fill(g, d.Shadow, new RectangleF(r.X + shadow, r.Y + shadow, r.Width, r.Height)); Fill(g, color ?? d.Panel, r); using var p = new Pen(d.Light?Design.C("#665579"):Design.C("#09070c"),borderWidth); g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); }
    void Hit(RectangleF r, Action action, string label = null, bool fixedPosition = false, bool caption = false) { hits.Add((new RectangleF(r.X * zoom, (r.Y - (fixedPosition ? 0 : scroll.Value / zoom)) * zoom, r.Width * zoom, r.Height * zoom), action, label, caption)); }
    void Button(Graphics g,string label,RectangleF box,Action action,Color? color=null,string icon=null,bool fixedPosition=false) {
        void Draw(Graphics target, RectangleF area)
        {
            Color bg = color ?? d.Deep;
            Fill(target, bg, area);
            bool selected = bg.ToArgb() == d.Selection.ToArgb();
            Color ink = selected ? (d.Light ? d.Heading : Design.C("#45494d")) : d.Ink;
            if (icon != null) {
                float side = area.Height - 12;
                ImageAt(target, icon, new RectangleF(area.X + 6, area.Y + 4, side, side));
            }
            if (label.Length > 0) {
                float inset = icon == null ? 3 : 43;
                TextAt(target, label, area.X + inset, area.Y + (area.Height - 26) / 2, area.Width - inset - 3, 14, ink, icon == null);
            }
        }
        Draw(g, box);
        if (action == null) return;
        Hit(box, action, null, fixedPosition);
        RegisterButtonArt(Draw);
    }
    static readonly string[] MainPages = {"training","log","table","backups","info"};
    void Header(Graphics g,float w){
        float cx=w/2;Button(g,d.T("ui.check-for-updates"),new RectangleF(12,17,139,28),CheckUpdates);
        string[] keys={"1-1","legacy","DLC:lobber"},names={"1.1+","Legacy","DLC"};float[] widths={45,61,47};Color[] colors={Design.C("#9370db"),Design.C("#20b2aa"),Design.C("#9fe2bf")};float bx=cx-81;
        if(page is "training" or "log" or "table" or "fun")for(int i=0;i<3;i++){int index=i;var r=new RectangleF(bx,17,widths[i],29);Fill(g,d.Shadow,new RectangleF(r.X+3,r.Y+3,r.Width,r.Height));
            bool active=d.Category.Split(':')[0]==keys[i].Split(':')[0];
            void DrawCategory(Graphics target, RectangleF area)
            {
                Fill(target,colors[index],area);
                if(active){using var outline=new Pen(Color.White,2);target.DrawRectangle(outline,area.X+1,area.Y+1,area.Width-2,area.Height-2);}
                TextAt(target,names[index],area.X+3,area.Y+(area.Height-23)/2,area.Width-6,13,index==0?Color.White:Design.C("#173c30"),true);
            }
            DrawCategory(g,r);if(!active){Hit(r,()=>{StartWeaponMenu(keys[index].StartsWith("DLC"));d.Category=keys[index];recentLimit=bossLimit=AttemptPageSize;bossName=null;chartZoom=1;chartOffset=0;graphIdentity=null;focusedOverallBoss=null;RefreshStats();});RegisterButtonArt(DrawCategory);}bx+=widths[i]+5;}
        LayoutWeaponMenu(cx);
        HeaderIcon(g,"assets/icons/"+(d.Language=="en"?"br flag.png":"us flag.png"),new RectangleF(w-84,17,34,30),()=>{d.Language=d.Language=="en"?"pt-BR":"en";Invalidate();});HeaderIcon(g,"assets/icons/"+(d.Light?"dark mode.png":"light mode.png"),new RectangleF(w-44,17,30,30),()=>{d.Light=!d.Light;Invalidate();});
        Button(g, "", new RectangleF(w - 52, 67, 40, 40), page=="fun" ? null : ()=>Navigate("fun"), page=="fun" ? d.Selection : d.Deep, d.Portrait("King Dice"));
        string[] labels={d.T("nav.training"),d.T("autolog.title"),d.T("nav.time-table"),"",""},icons={"training.png","boss-log.png","time-table.png","backups.png","info.png"};
        bool named=w>=1120;float[] navWidths=named?new[]{99f,128f,116f,40f,40f}:new[]{40f,40f,40f,40f,40f};float total=navWidths.Sum()+37,x=cx-total/2;Box(g,new RectangleF(x,62,total,50),d.Deep,2);x+=5;
        for(int i=0;i<MainPages.Length;i++){string target=MainPages[i];if(i==3){Line(g,d.Border,x+2,67,x+2,105);x+=11;}var r=new RectangleF(x,67,navWidths[i],40);Button(g,named?labels[i]:"",r,page==target?null:()=>Navigate(target),page==target?d.Selection:d.Deep,"assets/icons/"+icons[i]);if(i>=3 && page!=target)Hit(r,()=>Navigate(target),d.T(i==3?"nav.backups":"ui.info-aria"));x+=navWidths[i]+4;}
        Line(g,d.Border,12,118,w-12,118,2);
    }
    void HeaderIcon(Graphics g,string path,RectangleF rect,Action action){ImageAt(g,path,rect);Hit(rect,action);RegisterButtonArt((target,area)=>ImageAt(target,path,area));}
    void Training(Graphics g,float x,float y,float w){
        float start=x+w/2-195;TextAt(g,d.T("training.comparison"),start,y,110,13,d.Muted);
        void Radio(float xx,string text,bool selected,Action action){using var pen=new Pen(d.Border);g.DrawEllipse(pen,xx,y+7,12,12);if(selected){using var brush=new SolidBrush(d.Selection);g.FillEllipse(brush,xx+3,y+10,6,6);}TextAt(g,text,xx+18,y,105,13);if(!selected)Hit(new RectangleF(xx,y,18+Math.Min(105,g.MeasureString(text,FontAt(13)).Width),28),action);}
        Radio(start+113,d.T("training.pb"),!averageComparison,()=>{averageComparison=false;Invalidate();});Radio(start+175,d.T("training.average-of"),averageComparison,()=>{averageComparison=true;Invalidate();});
        var input=new RectangleF(start+305,y,66,26);Fill(g,d.Deep,input);using(var pen=new Pen(editingCount?d.Selection:d.Border))g.DrawRectangle(pen,input.X,input.Y,input.Width,input.Height);TextAt(g,editingCount?countEditText:comparisonCount.ToString(),input.X+6,input.Y+2,input.Width-12,13);Hit(input,()=>{editingCount=true;countEditText=comparisonCount.ToString();countReplace=true;Invalidate();});
        y+=42;float board = w - 240, col = (board - 12) / 2; int idx = 0; float[] cy = { y, y }; foreach (var isle in d.Isles) { int column = d.Category.StartsWith("DLC") ? 0 : Math.Min(idx, 2) % 2; if (idx == 3) column = 0; float ix = x + column * (col + 12); float iy = cy[column]; Isle(g, isle, ix, iy, col); cy[column] += 26 + isle["levels"].AsArray().Count * 30 + 12; idx++; } float totalY = d.Category.StartsWith("DLC") ? y : cy[1]; float tx = x + col + 12; Total(g, tx, totalY, col); Distribution(g, x + board + 12, y, 226); contentHeight = Math.Max(contentHeight, Math.Max(cy.Max()-12,totalY+30+(d.Isles.Count()+(d.Route["residual"]!=null?2:1))*32)); }
    double? Comparison(string name) { if (!averageComparison) return Stat(name).BestClearSeconds; return RecentClearAverage(activity, name, comparisonCount); }
    static double? RecentClearAverage(IEnumerable<RunDatabase.ActivityRow> history, string boss, int count)
    {
        // GetCategoryActivity returns recorded_at, kind, id in ascending order.
        var clears = history.Where(a => a.BossName == boss && !a.IsDeath && a.Cleared).TakeLast(count).ToArray();
        return clears.Length == count ? clears.Average(a => a.TimeSeconds) : null;
    }

    void Isle(Graphics g, JsonObject isle, float x, float y, float w)
    {
        var bosses = isle["levels"].AsArray();
        Box(g, new RectangleF(x, y, w, 26 + bosses.Count * 30));
        IsleTone(g, Design.S(isle, "name"), new RectangleF(x, y, w, 26), Design.C(Design.S(isle, "color")));
        TextAt(g, d.Name(Design.S(isle, "name")), x, y + 3, w, 15, Design.C(Design.S(isle, "textcolor", "#000000")), true);
        y += 26;
        foreach (var entry in bosses)
        {
            var boss = entry.AsObject();
            string name = Design.S(boss, "name");
            var row = new RectangleF(x, y, w, 30);
            Hit(row, () => OpenBoss(name));
            bool hovered = hits[^1].Box == hotBox && hits[^1].Box.Contains(mouse);
            var nameColor = Design.C(Design.S(boss, "background"));
            var ink = Design.C(Design.S(boss, "color"));
            Fill(g, hovered ? Blend(ink, nameColor, .2f) : nameColor, new RectangleF(x, y, w - 120, 30));
            if (hovered) Fill(g, ink, new RectangleF(x, y + 2, 3, 26));
            float size = hovered ? 28 : 22;
            ImageAt(g, d.Portrait(name), new RectangleF(x + 17 - size / 2, y + 15 - size / 2, size, size));
            TextAt(g, d.Name(name), x + 34, y + 1, w - 158, 16, ink);
            double? time = Comparison(name); int rank = time.HasValue ? d.Rank(boss, time.Value) : 18; Fill(g, time.HasValue ? d.RankBg(rank) : d.Deep, new RectangleF(x + w - 120, y, 120, 30)); TextAt(g, time.HasValue ? Design.Time(time.Value) : "—", x + w - 116, y + 1, 78, 16, time.HasValue ? d.RankInk(rank) : d.Muted); TextAt(g, time.HasValue ? d.Ranks[rank] : "—", x + w - 39, y + 1, 37, 14, time.HasValue ? d.RankInk(rank) : d.Muted);
            y += 30;
        }
    }
    void Total(Graphics g, float x, float y, float w)
    {
        var rows = new List<(string Label, Color Bg, Color Ink, double? Value, double[] Thresholds)>();
        foreach (var isle in d.Isles) { var levels = isle["levels"].AsArray().Select(b => b.AsObject()).ToArray(); var values = levels.Select(b => Comparison(Design.S(b, "name"))).ToArray(); rows.Add((Design.S(isle, "name"), Design.C(Design.S(isle, "color")), Design.C("#20124d"), values.All(v => v.HasValue) ? values.Sum(v => v.Value) : null, Enumerable.Range(0, 19).Select(r => levels.Sum(b => d.Times(b)[r])).ToArray())); }
        double? sob = rows.All(row => row.Value.HasValue) ? rows.Sum(row => row.Value.Value) : null;
        if (d.Route["residual"] is JsonObject residual)
        {
            var ranks = TrainingRanks().Select(entry => entry.Rank).ToArray();
            int averageRank = ranks.Length == 0 ? 0 : (int)Math.Round(ranks.Average(), MidpointRounding.AwayFromZero);
            var thresholds = d.Times(residual);
            double estimate = thresholds[averageRank];
            rows.Add(("Residual", Color.Gray, Design.C("#20124d"), estimate, thresholds));
            sob += estimate;
        }
        var sums = Enumerable.Range(0, 19).Select(rank =>
            Math.Round(rows.Sum(row => row.Thresholds[rank]), 2, MidpointRounding.AwayFromZero)).ToArray();
        rows.Add(("Sob", Design.C("#1d595e"), Design.C("#faeb69"), sob, sums));
        Box(g, new RectangleF(x, y, w, 30 + rows.Count * 32)); Fill(g, d.Accent, new RectangleF(x, y, w, 30)); TextAt(g, d.T("header.total"), x, y + 3, w, 16, d.Heading, true); y += 30;
        foreach (var row in rows) { IsleTone(g, row.Label, new RectangleF(x, y, w * .55f, 32), row.Bg); TextAt(g, d.Name(row.Label), x + 5, y + 4, w * .55f - 10, 14, row.Ink); int rank = row.Value.HasValue ? Array.FindIndex(row.Thresholds, v => row.Value.Value <= v) : 18; rank = rank < 0 ? 18 : rank; Fill(g, row.Value.HasValue ? d.RankBg(rank) : d.Deep, new RectangleF(x + w * .55f, y, w * .45f, 32)); TextAt(g, row.Value.HasValue ? Design.Time(row.Value.Value) : "—", x + w * .55f + 4, y + 4, w * .45f - 34, 14, row.Value.HasValue ? d.RankInk(rank) : d.Muted); TextAt(g, row.Value.HasValue ? d.Ranks[rank] : "—", x + w - 32, y + 4, 29, 12, row.Value.HasValue ? d.RankInk(rank) : d.Muted, true); y += 32; }
    }
    IEnumerable<(string Name, int Rank)> TrainingRanks()
    {
        foreach (var boss in d.Bosses)
        {
            string name = Design.S(boss, "name");
            if (Comparison(name) is double time) yield return (name, d.Rank(boss, time));
        }
    }

    void Distribution(Graphics g, float x, float y, float w)
    {
        var groups = TrainingRanks().GroupBy(entry => entry.Rank).OrderBy(group => group.Key).ToArray();
        int total = groups.Sum(group => group.Count());
        if (total > 0)
        {
            float angle = -90;
            foreach (var group in groups)
            {
                float sweep = 360f * group.Count() / total;
                using var brush = new SolidBrush(d.RankBg(group.Key));
                g.FillPie(brush, x + (w - 136) / 2, y, 136, 136, angle, sweep);
                angle += sweep;
            }
            y += 150;
        }

        const int iconSize = 22, iconStep = 24;
        int iconsPerRow = Math.Max(1, (int)((w - 76) / iconStep));
        int RowHeight(int count) => ((count + iconsPerRow - 1) / iconsPerRow) * iconStep + 4;
        float height = Math.Max(140, 70 + groups.Sum(group => RowHeight(group.Count())));
        Box(g, new RectangleF(x, y, w, height));
        Fill(g, d.Accent, new RectangleF(x, y, w, 30));
        TextAt(g, d.T("personal.rank-distribution"), x + 8, y + 3, w - 16, 16, d.Heading);
        TextAt(g, total + " / " + d.Bosses.Count(), x + 8, y + 36, w - 16, 13, d.Muted);
        float rowY = y + 64;
        foreach (var group in groups)
        {
            Fill(g, d.RankBg(group.Key), new RectangleF(x + 8, rowY, 38, 21));
            TextAt(g, d.Ranks[group.Key], x + 8, rowY, 38, 12, d.RankInk(group.Key), true);
            TextAt(g, group.Count().ToString(), x + 48, rowY, 23, 12, center: true);
            int index = 0;
            foreach (var boss in group)
            {
                var icon = new RectangleF(x + 71 + index % iconsPerRow * iconStep,
                    rowY + index / iconsPerRow * iconStep, iconSize, iconSize);
                ImageAt(g, d.Portrait(boss.Name), icon);
                Hit(icon, () => OpenBoss(boss.Name), d.Name(boss.Name));
                index++;
            }
            rowY += RowHeight(index);
        }
        if (total == 0) TextAt(g, d.T("personal.no-times"), x + 10, y + 95, w - 20, 14, d.Muted, true);
        contentHeight = Math.Max(contentHeight, y + height + 6);
    }
    void Log(Graphics g, float x, float y, float w)
    {
        TextAt(g,d.T("autolog.title"),x,y,w,28,d.Heading);float titleWidth=g.MeasureString(d.T("autolog.title"),FontAt(28),PointF.Empty,StringFormat.GenericTypographic).Width;TextAt(g,"| "+d.T("autolog.playtime")+": "+Design.Duration(db.GetTotalPlaytimeSeconds()),x+titleWidth+5,y+10,w-titleWidth-5,15,d.Ink); y += 59; if (view != "bosses" || bossName != null) { Button(g, d.T("autolog.back"), new RectangleF(x, y, 130, 36), ()=>Navigate("log")); y += 48; }
        if (view is "overall" or "comparison") {
            float tabsX=x+140,tabsY=y-48;
            Button(g,d.T("autolog.progress"),new RectangleF(tabsX,tabsY,95,36),view=="overall"?null:()=>SelectOverallView("overall"),view=="overall"?d.Selection:d.Deep);
            Button(g,d.T("autolog.comparison-title"),new RectangleF(tabsX+100,tabsY,180,36),view=="comparison"?null:()=>SelectOverallView("comparison"),view=="comparison"?d.Selection:d.Deep);
        }
        if (view == "comparison") { ComparisonGraph(g, x, y, w); return; }
        if (view == "overall") { Overall(g, x, y, w); return; }
        if (bossName != null) { Boss(g, x, y, w); return; }
        int columns = Math.Max(2, (int)(w / 235)), i = 0; float cardW = (w - (columns - 1) * 12) / columns; foreach (var b in d.Bosses) { float cx = x + (i % columns) * (cardW + 12), cy = y + (i / columns) * 176; Card(g, b, new RectangleF(cx, cy, cardW, 164)); i++; }
        y += (int)Math.Ceiling(i / (float)columns) * 176 + 8; TextAt(g, d.T("autolog.recent"), x, y, w - 180, 20, d.Heading); Button(g, d.T("autolog.clear-all"), new RectangleF(x + w - 175, y, 175, 30), ClearAll); y += 42; Recent(g, activity, x, y, w, false);
    }
    void PaintBossCard(Graphics g,JsonObject b,RectangleF r){
        string name=Design.S(b,"name");var stats=Stat(name);Color ink=Design.C("#211c14");var frame=Asset("assets/backgrounds/boss card.png");Fill(g,Design.C("#ddd0b6"),r);if(frame!=null)NineSlice(g,frame,r);
        var nameBox=new RectangleF(r.X+18,r.Y+18,r.Width-36,32);Fill(g,Blend(Design.C(Design.S(b,"background")),Design.C("#ddd0b6"),.45f),nameBox);TextAt(g,d.Name(name),nameBox.X+5,nameBox.Y+2,nameBox.Width-10,18,ink,true);
        float infoWidth=r.Width-98;TextAt(g,d.T("autolog.clears-label"),r.X+19,r.Y+56,infoWidth-28,14,ink);TextAt(g,stats.Clears.ToString(),r.X+19+infoWidth-30,r.Y+51,30,19,ink,true);
        TextAt(g,d.T("autolog.total-deaths"),r.X+19,r.Y+84,infoWidth-28,14,ink);TextAt(g,stats.Deaths.ToString(),r.X+19+infoWidth-30,r.Y+79,30,19,ink,true);
        ImageAt(g,d.Portrait(name),new RectangleF(r.Right-77,r.Y+57,58,58));string label=d.T("autolog.playtime");TextAt(g,label,r.X+19,r.Y+118,r.Width-38,14,ink);float labelWidth=g.MeasureString(label,FontAt(14)).Width+5;TextAt(g,Design.Duration(stats.TotalPlaytimeSeconds),r.X+19+labelWidth,r.Y+117,r.Width-38-labelWidth,15,ink);

    }
    void NineSlice(Graphics g, Image im, RectangleF r) { float[] sx = { 0, 45, im.Width - 45, im.Width }, sy = { 0, 45, im.Height - 70, im.Height }, dx = { r.Left, r.Left + 12, r.Right - 12, r.Right }, dy = { r.Top, r.Top + 12, r.Bottom - 19, r.Bottom }; for (int iy = 0; iy < 3; iy++) for (int ix = 0; ix < 3; ix++) g.DrawImage(im, new RectangleF(dx[ix], dy[iy], dx[ix + 1] - dx[ix], dy[iy + 1] - dy[iy]), new RectangleF(sx[ix], sy[iy], sx[ix + 1] - sx[ix], sy[iy + 1] - sy[iy]), GraphicsUnit.Pixel); }
    static Color Blend(Color a, Color b, float t) => Color.FromArgb((int)(a.R * t + b.R * (1 - t)), (int)(a.G * t + b.G * (1 - t)), (int)(a.B * t + b.B * (1 - t)));
    void SelectOverallView(string next) { view=next;bossName=null;scroll.Value=0;chartKey="";graphBox=sliderBox=RectangleF.Empty;Invalidate(); }
    void Sidebar(Graphics g, float h) {
        float top=Math.Max(0,132-scroll.Value/zoom);var bosses=d.Bosses.ToArray();float bh=Math.Min(40,(h-top-6)/(bosses.Length+1))-1;
        for(int i=0;i<=bosses.Length;i++) {
            var b=i>0?bosses[i-1]:null;var r=new RectangleF(12,top+i*(bh+1),42,bh);
            Fill(g,b==null?Design.C("#756080"):Design.C(Design.S(b,"background")),r);
            if(b!=null)ImageAt(g,d.Portrait(Design.S(b,"name")),new RectangleF(r.X+8,r.Y+Math.Max(0,(r.Height-28)/2),26,Math.Min(30,r.Height)));
            else ImageAt(g,"assets/icons/overall-progress.png",new RectangleF(r.X+7,r.Y+2,28,r.Height-4));
            if (b == null ? view == "overall" : bossName == Design.S(b,"name")) continue;
            Hit(r,()=>{if(b!=null){OpenBoss(Design.S(b,"name"));return;}chartZoom=1;chartOffset=0;SelectOverallView("overall");},b==null?d.T("autolog.overall-title"):d.Name(Design.S(b,"name")),true,true);
        }
    }
    void Recent(Graphics g, IEnumerable<RunDatabase.ActivityRow> source, float x, float y, float w, bool single) { int limit = single ? bossLimit : recentLimit; var rows = source.OrderByDescending(a => a.RecordedAtUtc).ThenByDescending(a => a.Id).Take(limit).ToArray(); int cols = Math.Max(1, (int)(w / 260)); float cw = (w - 8 * (cols - 1)) / cols; for (int i = 0; i < rows.Length; i++) { var a = rows[i]; float cx = x + i % cols * (cw + 8), cy = y + i / cols * 88; if(cy+80<scroll.Value/zoom||cy>(scroll.Value+ClientSize.Height)/zoom)continue; Box(g, new RectangleF(cx, cy, cw, 80)); TextAt(g, single ? a.RecordedAtUtc.ToLocalTime().ToString("g") : d.Name(a.BossName), cx + 8, cy + 3, cw - 16, 14); TextAt(g, a.IsDeath ? d.T("result.death") : a.Cleared ? d.T("result.clear") : d.T("result.fail"), cx + 8, cy + 28, cw / 2, 13, a.IsDeath ? Color.IndianRed : d.Heading); if (!single) { Hit(new RectangleF(cx+6,cy+2,cw-12,24),()=>OpenBoss(a.BossName)); TextAt(g,a.RecordedAtUtc.ToLocalTime().ToString("g"),cx+8,cy+52,cw-84,12,d.Muted); } if (!a.IsDeath) TextAt(g, Design.Time(a.TimeSeconds), cx + cw / 2, cy + 28, cw / 2 - 8, 14); Button(g, d.T("autolog.delete"), new RectangleF(cx + cw - 70, cy + 53, 62, 23), () => { if (MessageBox.Show(d.T("autolog.delete-attempt-confirm"), Text, MessageBoxButtons.YesNo) == DialogResult.Yes) { if (a.IsDeath) db.DeleteDeath(a.Id); else db.DeleteAttempt(a.Id); RefreshStats(); } }); } float end = y + (float)Math.Ceiling(rows.Length / (double)cols) * 88; if (source.Count() > limit) Button(g, d.T("autolog.load-more"), new RectangleF(x + w / 2 - 75, end + 8, 150, 30), () => { if(single) bossLimit += AttemptPageSize; else recentLimit += AttemptPageSize; Invalidate(); }); contentHeight = end + 65; }
    void Backups(Graphics g, float x, float y, float w) { w = Math.Min(800, w); Box(g, new RectangleF(x, y, w, 220)); Fill(g, d.Accent, new RectangleF(x + 14, y + 14, w - 28, 32)); TextAt(g, d.T("info.backup-title"), x + 22, y + 17, w - 44, 20, d.Heading); TextAt(g, d.T("info.backup-description"), x + 18, y + 65, w - 36, 13, d.Muted); Button(g, d.T("info.export-all"), new RectangleF(x + 18, y + 110, 210, 35), Export); Button(g, d.T("info.import-backup"), new RectangleF(x + 242, y + 110, 210, 35), Import); TextAt(g, dataDir, x + 18, y + 167, w - 36, 12, d.Muted); contentHeight = y + 245; }
    void ClearAll() { if (MessageBox.Show(d.T("autolog.delete-all-confirm"), Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return; Export(); string word = d.T("autolog.delete-all-word"); if (Prompt(d.T("autolog.delete-all-verify").Replace("{word}", word), "") == word && MessageBox.Show(d.T("autolog.delete-acknowledge"), Text, MessageBoxButtons.YesNo) == DialogResult.Yes) { db.ClearAttempts(); RefreshStats(); } }
    static string Prompt(string label, string value) { using var f = new Form { Text = label, Size = new Size(480, 170), StartPosition = FormStartPosition.CenterParent }; var input = new TextBox { Text = value, Dock = DockStyle.Top }; var ok = new Button { Text = "OK", Dock = DockStyle.Bottom, DialogResult = DialogResult.OK }; f.Controls.Add(input); f.Controls.Add(ok); f.AcceptButton = ok; return f.ShowDialog() == DialogResult.OK ? input.Text : null; }

}
