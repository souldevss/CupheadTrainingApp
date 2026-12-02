# Native / WebView2 comparison

This opt-in test runs the current C# renderer or the actual WebView2 control with the current app shell and JavaScript graphs. It never opens the production history database or the normal WebView profile. Both modes use the same deterministic history: 20 bosses, either 65 or 1,000 clears per boss, and one death after every fourth clear.

Build from the repository root:

```powershell
dotnet publish .\NativeUI\Benchmark\Benchmark.csproj -c Release -r win-x64 --self-contained true -p:NuGetAudit=false -o .\artifacts\RendererComparison
```

Write `benchmark-config.json` beside the executable, then open `CupheadRendererBenchmark.exe`:

```json
{"mode":"native","clears":1000,"run":"native-1000-example","seconds":6}
```

Use `webview` for the other mode. Wait for `results/ready.json`, bring the test window to the foreground, and create an empty `results/<run>.start` file. Keep the window visible until it closes. Use a new run name each time. The executable records JSON measurements and one screenshot before each stage. Reverse the order for repeated comparisons and close other benchmark instances first.

For a short native follow-up, add `"stages":["overall-smoothing"]` to the configuration. `"mode":"profile"` instead runs the native offscreen renderer benchmark with the configured fixture size and writes `benchmark.json`; this mode does not use the foreground gate and must not be interpreted as display FPS.

Add `"variation":"wild"` to exercise a deterministic, jagged history. The first boss retains the requested clear count; the others include 2, 17, 65 and up to twice the requested number of clears. Clear times combine independent noise, oscillation, slower stretches and fast/slow outliers. Deaths include clustered streaks of up to seven. The same fixed seed and generator are used by both renderers. Each report includes the actual per-boss counts, total outcomes and clear-time range. Standard and wild runs are different workloads and must be reported separately.

The six stages are settled boss graph, continuous boss smoothing, boss hover, boss zoom/pan, continuous overall smoothing, and overall hover. The smoothing input follows a 1.4-second cosine sweep through 98% of the slider. Zoom varies from 1x to 5x while panning. Each graph warms for 1.5 seconds before measurements; screenshots are outside the measured interval. Both windows have a 1366 × 850 client area. WebView zoom compensates for Windows DPI so CSS pixels match the native renderer's physical-pixel layout; the graph scrolls into view before measuring.

CPU includes the host and all reported WebView2 child processes. CPU machine percentage divides total CPU seconds by elapsed seconds and logical processors. Memory is aggregate private bytes in MiB; working-set sums are also saved, but can double-count shared memory. Tracking, updates, imports, and backups are inactive. Initial load and cold-start performance are not measured. A fresh WebView profile loads the full shell and its normal background preloads.

The 16 ms driver callback intervals measure UI responsiveness. A high-resolution input timer posts at most one pending native input, modeling mouse input without depending on WinForms' lower-resolution animation timers. The browser uses its own 16 ms event timer. Native paint/graph-render calls, browser animation callbacks, and SVG mutation intervals are recorded separately. **None is measured monitor/DWM FPS.** Browser mutations are collapsed within each animation frame; native paint calls can exceed display refresh. Compare CPU/memory and long callback stalls, and inspect update cadence without treating those different counters as equivalent FPS measurements.

`Sample-Gpu.ps1 -Output <results-directory>` optionally records Windows GPU Engine counters once per second until `<results-directory>/stop-gpu` exists. Join samples to each stage's UTC timestamps and process IDs. Sum the processes on each physical engine and take the busiest engine. This excludes the shared Desktop Window Manager, so it cannot establish total GPU cost of a software-rendered WinForms window. The sampler itself adds a small, common overhead.

The test build shares the source renderers; the native production test project does not reference WebView2 or ship the benchmark host. Only partial hooks with no implementation remain in ordinary native builds.

The newer native Overall Progress path rasterizes immutable frame snapshots on one worker. It holds one pending request and one completed result, reuses a bounded surface pool, and cancels results from old page/category/size epochs. `graphUpdates` now counts completed images presented to the native cache for that path. The output also records request-to-cache image age (`rasterAgeMeanMs` / `rasterAgeP95Ms`) and a non-null `rasterError` if the worker fell back to synchronous rendering. These values help distinguish responsive input from a delayed graph. They do not measure monitor FPS or input-to-screen latency.

See [the Direct2D follow-up](DIRECT2D-RESULTS.md) for the newer native backend. Set renderer to `direct2d` to request it, `gdi` for the worker baseline, or `direct2d-fail` for an injected initialization failure. Presentation is capped to the detected monitor refresh rate. Hardware validation records rendererUsed, hardware, directError, and presentationLimitHz. Each UI input tick checks foreground focus; discard performance runs with foregroundMisses greater than zero. Validation stages overall-resize, overall-recreate, and overall-theme check correctness, not comparative performance.
