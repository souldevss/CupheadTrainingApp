# Native C# interface

Starting with **v1.5.0**, this is the standard Windows interface. The root `CupheadTrainingApp.csproj` compiles it with the shared tracking, database, and update services. WebView2 is not referenced or loaded by the regular app.

Build the standard app from the repository root:

```powershell
dotnet build .\CupheadTrainingApp.csproj -c Release
dotnet run --project .\CupheadTrainingApp.csproj -c Release
```

The interface uses the bundled Cuphead Vogue font, game artwork, shared rank/category data, English/Portuguese labels, dark/light modes, native backup dialogs and update dialogs. Graphs retain smoothing, hover, zoom/pan, live attempts and animated transitions. Overall Progress has **Progress** and **Boss comparison** buttons; the comparison uses paired bars and opens individual bosses when clicked.

## Data and updates

The standard app opens the existing `%LocalAppData%\CupheadTrainingLog\training.db`. A consistent SQLite safety copy is created once, before the first native launch, in `Backups\training-before-native-v1.5.0.db`. It is never overwritten on later launches. Language, category and light mode can migrate from v1.4's automatic backup when native preferences do not exist.

Backups use the existing JSON envelope and database schema, retain prior saved web settings, and add native preferences. Automatic backups update at startup and every ten minutes at the existing `Backups\cuphead-training-auto-backup.json` path. The shared updater checks on startup and supports release notes, verified downloads and restart.

`CupheadTrainingApp.Native.csproj` remains an opt-in isolated preview for development. It uses `%LocalAppData%\CupheadTrainingApp-NativeTest`, copies the main database only on its first launch and never synchronizes that copy automatically. This preview opens the official release page instead of installing the production app over itself. Export/import deliberately to transfer preview history into the standard app.

## Rendering

Most UI uses cached supersampled GDI+ surfaces, bounded image caches, graph-only damage regions and pooled interpolation buffers. Overall Progress uses hardware Direct2D with cached paths and partial bitmap uploads, paced to the current display refresh rate by a coalesced one-shot timer. Hardware initialization failure falls back to a bounded GDI raster worker. No global Windows timer or display setting is changed.

Direct2D antialiasing and native font metrics can differ from the old WebView interface. This is not a pixel-for-pixel guarantee. See [the Direct2D follow-up](Benchmark/DIRECT2D-RESULTS.md) and [historical benchmarks](Benchmark/RESULTS.md) for measurements and limits. Callback intervals and submission counts are not measured display FPS.

## Checks and design data

Run `CupheadTrainingApp.exe --smoke` in a build folder to use synthetic history and render all eight views in dark/light modes. Results and screenshots are written beside the executable. Checks cover original graph math, interrupted transitions, hover, scrollbar bounds, partial/full rendering, backup merge/deduplication, migration and safety snapshots. Tracking, production history and update checks are disabled in this mode.

The separate `Benchmark` project can compare native and WebView renderers against identical synthetic histories. It is excluded from the standard release. Hardware hover, navigation, resize, target recreation, theme changes and injected fallback are checked separately from the software smoke path.

`design.json` contains categories, targets, rank colors, artwork and translations. After changing their shared web sources, run `node scripts/ExportNativeDesign.cjs` from the repository root and commit the refreshed snapshot. Node is a development utility only; the app and normal .NET build do not require it. Real game memory tracking still needs testing on supported Cuphead versions; it shares the existing production tracker.
