# Native app architecture

The root `CupheadTrainingApp.csproj` builds the Windows Forms app. Runtime images, fonts and sounds live in `Assets/`. Categories, targets and artwork paths live in `NativeUI/design.json`. UI text lives in `NativeUI/translations.json`.

## Responsibilities

- `NativeForm.cs` creates the window and connects its services. `Session.cs` polls the tracker and closes the session.
- `Navigation.cs` owns category changes. `TrainingPage.cs`, `LogPage.cs`, `TimeTable.cs`, `Backups.cs`, `Info.cs` and `Fun.cs` draw the pages.
- `Drawing.cs` owns shared drawing and hit targets. Rendering files own cached frames, graph geometry and presentation.
- `PianoController.cs` owns notes, input sources and octaves. `MidiPianoOutput.cs` owns the Windows MIDI handle. Failed note sends do not activate keys. Failed releases attempt a reset.
- `Services/AttemptTracker.cs` samples the game and processes observations. `Engine/` owns process attachment, version identification and memory reads.
- `Services/RunDatabase.cs` owns history queries, migrations and imports. `NativeData.cs` owns settings and backup files.

These are paths relative to the project root, except the files listed without a directory, which are in `NativeUI/`.

## Tracking and history

Game sampling is separate from attempt processing. Tests replay `AttemptSample` values to verify clears, retries, deaths, King Dice transitions and equipment rejection without attaching to Cuphead. `TrackingStatus` carries message keys and values; the interface translates them when displaying status.

The tracker requires a known game version and category-compatible equipment. `Engine/GameBuildVersion.cs` reads assembly metadata to distinguish the overlapping Legacy and 1.1 pointer layouts. It does not load or execute game assemblies. Incomplete native reads raise an error rather than supplying a fabricated timer value.

Schema changes and death migration run in one SQLite transaction. Backup imports use a separate transaction. They validate times, timestamps and categories, normalize timestamps to UTC, and merge records without replacing existing history. Old death totals become standalone death events during import. Repeated deaths with the same timestamp retain their count.

Settings and JSON backups use a temporary file followed by replacement. Before the first native migration, the app creates a separate SQLite safety copy with the SQLite backup API. Backup exports retain settings saved by earlier browser builds so older data can still be transferred.

## Rendering

Static interface content uses cached GDI+ surfaces at twice display resolution. A four-pixel filter resolves those surfaces to the window. Graph changes redraw their own regions.

Overall progress uses Direct2D when hardware initialization succeeds. Geometry and partial bitmap uploads stay on the UI thread. A deadline thread posts paint requests at the display refresh rate. It does not draw or access controls. Timer or rendering failures switch the app to the GDI path.

The GDI graph worker receives immutable geometry and style snapshots. It keeps the newest pending job and discards results from an earlier page, category or window size. Hover uses the displayed graph frame.

Callback intervals and submitted frames do not measure display FPS.

## Verification

Run `scripts/Verify.ps1` from the project root. The script builds the app, checks translations, assets and documentation links, then runs `--smoke` with synthetic history. The smoke run writes screenshots and `result.txt` beside the executable.

The checks cover database rollback and migration, legacy backup imports, timestamp normalization, tracking transitions, native memory reads, piano input and audio failures, rank data, reference graph calculations, animation interruption, partial rendering and worker cancellation. Screenshots cover each view in dark and light modes.

Use `CupheadTrainingApp.exe --benchmark` to measure the native renderer with synthetic history. Results are written to `benchmark.json`. Benchmark numbers do not establish behavior on every GPU or Cuphead build.

## Releases

`scripts/Publish.ps1` creates a self-contained Windows package. It includes `Web/app-shell.html` only as a compatibility marker for the v1.4 updater. The package has no WebView frontend or WebView2 dependency.

The update client checks release metadata, verifies the downloaded SHA-256 checksum and validates the package before launching `scripts/ApplyUpdate.ps1`. The installer stages replacements, keeps rollback copies and restarts the app. History stays in the user's local data directory.
