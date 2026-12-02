using System.Drawing;
using System.Text.Json.Nodes;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using CupheadTrainingApp.Services;
namespace CupheadTrainingApp.Native;
internal sealed class Design
{
    public JsonObject Root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "design.json"))).AsObject();
    public string Category = "1-1", Language = "en"; public bool Light;
    public JsonObject Route { get { var cat = Root["categories"].AsArray().First(c => c["id"].GetValue<string>() == Category.Split(':')[0]); return (Category.Contains(':') ? cat["subOptions"].AsArray().First(c => c["id"].GetValue<string>() == Category.Split(':')[1]) : cat).AsObject(); } }
    public IEnumerable<JsonObject> Isles => Route["islands"].AsArray().Select(n => n.AsObject());
    public IEnumerable<JsonObject> Bosses => Isles.SelectMany(i => i["levels"].AsArray().Select(n => n.AsObject()));
    public string T(string key) => Root["translations"]?[Language]?[key]?.GetValue<string>() ?? key;
    public string Percent(double value)=>value.ToString("0.#",System.Globalization.CultureInfo.GetCultureInfo(Language))+"%";
    public string Name(string name) => Language == "pt-BR" ? (Root["names"]?[name]?.GetValue<string>() ?? name) : name;
    public string Portrait(string name) => Root["cards"]?[name]?["src"]?.GetValue<string>();
    public string[] Ranks => rankNames??=Root["ranks"].AsArray().Select(n => n.GetValue<string>()).ToArray();
    public static string S(JsonNode n, string key, string fallback = "") => n?[key]?.GetValue<string>() ?? fallback;
    public static double N(JsonNode n, string key) => n?[key]?.GetValue<double>() ?? 0;
    static readonly Dictionary<string,Color> colorCache=new();
    readonly Dictionary<JsonObject,double[]> timeCache=new();string[] rankNames;Color[] rankBackgrounds,rankInks;
    public static Color C(string value){if(!colorCache.TryGetValue(value,out var color))colorCache[value]=color=ColorTranslator.FromHtml(value);return color;}
    public double[] Times(JsonObject boss){if(!timeCache.TryGetValue(boss,out var times))timeCache[boss]=times=boss["times"].AsArray().Select(n=>n.GetValue<double>()).ToArray();return times;}
    public int Rank(JsonObject boss, double seconds) { int r = Array.FindIndex(Times(boss), t => seconds <= t); return r < 0 ? 18 : r; }
    public Color RankBg(int r)=>(rankBackgrounds??=Root["ranksStyles"].AsArray().Select(n=>C(S(n,"background"))).ToArray())[r];
    public Color RankInk(int r)=>(rankInks??=Root["ranksStyles"].AsArray().Select(n=>C(S(n,"color"))).ToArray())[r];
    public Color Canvas => C(Light ? "#d8e4ef" : "#19182c"); public Color Panel => C(Light ? "#f4f7fc" : "#392853"); public Color Deep => C(Light ? "#dce7f2" : "#221b30"); public Color Ink => C(Light ? "#302746" : "#f0ecf3"); public Color Muted => C(Light ? "#59516e" : "#c4bacd"); public Color Heading => C(Light ? "#5936b8" : "#edc580"); public Color Border => C(Light ? "#88719e" : "#ac96bf"); public Color Accent => C(Light ? "#dfca87" : "#5b4677"); public Color Selection => C(Light ? "#e5d9b4" : "#d4b9f2"); public Color Shadow => C(Light ? "#256c67" : "#09070c");
    public static string Time(double s){double rounded=Math.Floor(Math.Max(0,s)*100+.5)/100;long minutes=(long)Math.Floor(rounded/60);return minutes+":"+(rounded-minutes*60).ToString("00.##",System.Globalization.CultureInfo.InvariantCulture);}
    public static string Duration(double s) { var t = TimeSpan.FromSeconds(Math.Max(0, Math.Floor(s))); return t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m {t.Seconds}s" : t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds}s" : $"{t.Seconds}s"; }
}
internal static class Entry
{
    [STAThread] static void Main(string[] args) { if(args.Contains("--smoke")){File.Delete(Path.Combine(AppContext.BaseDirectory,"smoke-error.txt"));if(File.Exists(Path.Combine(AppContext.BaseDirectory,"screenshots/result.txt")))File.Delete(Path.Combine(AppContext.BaseDirectory,"screenshots/result.txt"));}ApplicationConfiguration.Initialize(); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); try { using var form = new NativeForm(args); Application.Run(form); form.Dispose(); form.ReleaseGraphics(); } catch (Exception e) { if (args.Contains("--smoke")) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke-error.txt"), e.ToString()); Environment.ExitCode = 1; } else MessageBox.Show(e.ToString(), "Cuphead Training App"); } }
}
