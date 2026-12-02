# Previous WebView interface

This opt-in project preserves the former renderer for comparison and troubleshooting. The standard project at the repository root builds the native C# app starting with v1.5.0.

```powershell
dotnet run --project .\LegacyWebView\CupheadTrainingApp.WebView.csproj -c Release
```

This build requires WebView2 and uses the production database. Do not run both renderers against the game simultaneously. Its differently named executable does not support installing production updates over itself; use the standard app for updates.

`NativeUpdateMarker.html` is included in the native release as `Web/app-shell.html` solely because the v1.4.0 updater checks for that filename. The native app never loads it.
