namespace CupheadTrainingApp.Native;

internal static class Entry
{
    [STAThread]
    static void Main(string[] args)
    {
        if (args.Contains("--smoke"))
        {
            File.Delete(Path.Combine(AppContext.BaseDirectory, "smoke-error.txt"));
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "screenshots/result.txt")))
                File.Delete(Path.Combine(AppContext.BaseDirectory, "screenshots/result.txt"));
        }
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try
        {
            using var form = new NativeForm(args);
            try
            {
                Application.Run(form);
            }
            finally { form.Close(); form.ReleaseGraphics(); }
        }
        catch (Exception e) { if (args.Contains("--smoke")) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "smoke-error.txt"), e.ToString()); Environment.ExitCode = 1; } else MessageBox.Show(e.ToString(), "Cuphead Training App"); }
    }
}
