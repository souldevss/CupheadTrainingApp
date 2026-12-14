using System.Text.Json.Nodes;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    void SeedSmokeHistory()
    {
        int sequence = 0;
        foreach (var boss in d.Bosses)
        {
            for (int i = 0; i < 65; i++)
            {
                double seconds = Design.N(boss, "fRankTime") * (.95 - .003 * i) + Math.Sin(i) * 2;
                db.InsertAttempt(Design.S(boss, "name"), "native-test", true, seconds, DateTime.UtcNow.AddMinutes(-3000 + sequence++), "1-1");
                if (i % 4 == 0)
                    db.InsertDeath(Design.S(boss, "name"), "native-test", DateTime.UtcNow.AddMinutes(-3000 + sequence++), "1-1");
            }
        }
    }

    async Task RunSmokeAsync()
    {
        // Override the desktop's default window limit so CI captures the same viewport.
        MaximumSize = SizeFromClientSize(new Size(1366, 850));
        ClientSize = new Size(1366, 850);
        Check(ClientSize == new Size(1366, 850), "Smoke verification requires a 1366 by 850 viewport");
        await Task.Delay(100);
        Directory.CreateDirectory(smokeDir);
        int screenshots = 0;
        foreach (string language in new[] { "en", "pt-BR" })
            foreach (bool light in new[] { false, true })
                foreach (string screen in new[] { "training", "table", "bosses", "detail", "overall", "comparison", "backups", "info", "fun" })
                {
                    d.Language = language;
                    Text = d.T("page.title");
                    SetTrackingStatus(trackingStatus);
                    d.Light = light;
                    page = screen is "bosses" or "detail" or "overall" or "comparison" ? "log" : screen;
                    view = screen == "detail" ? "bosses" : screen;
                    bossName = screen == "detail" ? Design.S(d.Bosses.First(), "name") : null;
                    chartKey = null;
                    Invalidate();
                    await Task.Delay(350);
                    using (var primed = CaptureClient())
                    {
                    }
                    if (screen is not "bosses" and not "table")
                        Check(VerticalMaximum == 0, $"Unexpected scrollbar on {language}/{screen}: {VerticalMaximum}");
                    if (screen == "detail" && !light)
                    {
                        VerifyHoverAndMotion();
                        VerifyFastRenderer();
                    }
                    if (screen == "fun")
                        await VerifyWheelSpin();
                    if (screen == "table")
                        VerifyTableComparison();
                    if (screen == "training") VerifyPersonalBestEditing();
                    using var image = CaptureClient();
                    image.Save(Path.Combine(smokeDir, $"{language}-{(light ? "light" : "dark")}-{screen}.png"));
                    screenshots++;
                }
        File.WriteAllText(Path.Combine(smokeDir, "result.txt"),
            $"PASS: {checkCount} assertions; {stats.Count} bosses; {activity.Count} outcomes; {screenshots} view screenshots in English and Portuguese; database, tracking, memory, piano, wheel, graph math and rendering checks passed.");
        Close();
    }
}
