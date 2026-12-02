# Historical C# versus WebView2 — 30 November 2026

These results predate the Direct2D backend. See [the newer follow-up](DIRECT2D-RESULTS.md). The native app became the standard in v1.5.0 by user choice.

The then-current native C# preview saves substantial memory and uses less CPU during hover, but **it does not consistently beat WebView2 in responsiveness**. Its Overall Progress smoothing is the main remaining weakness. Keeping the WebView app is the better choice if smooth interaction is the priority today.

This is a local comparison on the user's Ryzen 5 5600GT (6 cores / 12 threads), Radeon integrated graphics, and Windows display at 125% scaling. It compares the current working-copy renderers, including the preceding native rendering optimizations, rather than the original unoptimized C# preview. WebView2 runtime: 158.0.4370.45. Both client areas are 1366 × 850, with WebView zoom 0.8 to match native physical-pixel layout.

## Validated stress test

Both modes used 20 bosses with 1,000 clears and 250 deaths each: 20,000 clears and 5,000 deaths in identical temporary databases. Every measured stage retained foreground focus. The six workloads lasted six seconds each, after a 1.5-second settling period. WebView includes its child processes and the full app shell. All original history and profiles remain outside this test.

| Workload | C# CPU | WebView CPU | C# private memory | WebView private memory |
|---|---:|---:|---:|---:|
| Settled boss graph | 0.2% | 0.6% | 118 MiB | 365 MiB |
| Boss smoothing | 8.5% | 9.8% | 129 MiB | 413 MiB |
| Boss hover | 1.9% | 6.1% | 128 MiB | 445 MiB |
| Boss zoom and pan | 8.6% | 9.7% | 128 MiB | 479 MiB |
| Overall smoothing | 8.4% | 10.6% | 139 MiB | 587 MiB |
| Overall hover | 1.9% | 6.1% | 139 MiB | 578 MiB |

CPU is percentage of the whole 12-thread machine. Memory columns are mean aggregate private bytes during each stage. Peak private memory across all stages was **145 MiB for C# versus 597 MiB for WebView**, about 76% less for C#.

## Responsiveness

The benchmark tried to deliver input every 16 ms. A high-resolution native timer posts at most one pending input, representing continuous mouse/slider activity without accumulating a queue. Browser input uses a 16 ms event timer. The native app's own animation timer remains unchanged.

| Workload | C# serviced inputs/s | WebView serviced inputs/s | C# p95 callback interval | WebView p95 callback interval |
|---|---:|---:|---:|---:|
| Boss smoothing | 58.0 | 58.8 | 20.4 ms | 18.1 ms |
| Boss hover | 61.7 | 59.5 | 16.5 ms | 18.0 ms |
| Boss zoom and pan | 58.3 | 59.3 | 21.9 ms | 18.1 ms |
| Overall smoothing | **34.7** | **58.5** | **54.2 ms** | **18.3 ms** |
| Overall hover | 61.8 | 59.8 | 16.5 ms | 17.7 ms |

During Overall Progress smoothing, C# had 18 input intervals above 50 ms and a maximum of 78.7 ms; WebView had zero above 50 ms and a maximum of 22.7 ms. C#'s lower CPU in this particular workload also reflects serving fewer inputs. It is not evidence of equivalent smoothness at lower CPU.

These are **UI callback intervals, not measured display FPS or input-to-screen latency**. Native paints, browser animation callbacks, and SVG geometry mutations are separate counters in the raw results. Their rates must not be presented as an apples-to-apples FPS comparison. The boss SVG renderer also deliberately throttles its graph updates, independently of the browser event loop.

## Limits and reproduction

This is one valid pass per renderer at the stress size. Longer repeated/counterbalanced tests were stopped to free the PC for the user. The 65-clear native trial lost foreground focus when the user returned to chat, and earlier setup trials had different input pacing or fixture injection; they are excluded. Do not use this single-machine test to claim all C# frameworks or low-end PCs behave the same way. Cold start, tracking a live game, tab switching and battery consumption were not measured.

The optional GPU collector stopped on an invalid Windows counter sample before these valid passes. **GPU results are unavailable**, and no GPU winner is claimed. The sampler now tolerates transient counter errors for future runs. Even valid process-attributed GPU counters omit the shared Desktop Window Manager's cost.

See [README.md](README.md) for running the opt-in harness. Raw validated files are `artifacts/RendererComparison/results/native-1000-1.json` and `webview-1000-2.json`. The folder also contains screenshots, hardware information, source hashes, a manifest identifying excluded trials, and generated `summary.json` / `summary.csv`. `Summarize.ps1` regenerates the summary from the manifest.

Both the benchmark publish and the normal native project build passed. The normal native build excludes the benchmark host and its WebView2 dependency. No release was published.

## December 1 native optimization

The native renderer now uses continuous overall strokes, linear-time alignment of sorted curve vertices, a shared timestamp when retargeting interrupted animations, and separate slider/plot damage regions. Smoothing no longer repaints static headings, controls or legend portraits. Boss curves retain their rank colors. Averaging values, death-rate samples, graph transitions, and hit targets are preserved.

| Overall smoothing, 1,000 clears/boss | Before | Optimized |
|---|---:|---:|
| CPU render work, 1366 × 850 | 33.2 ms | 19.7 ms |
| CPU render work, 1920 × 1080 | 31.6 ms | 17.3 ms |
| Foreground input callback interval, p95 | 54.2 ms | 34.0 ms |
| Serviced input callbacks/s | 34.7 | 51.8 |
| Whole-machine CPU during foreground run | 8.4% | 8.1% |
| Foreground private-memory peak | 145 MiB | 148 MiB |

The before/after CPU render tests use the same 1,000-clear fixture and 40 rapid changes per resolution. They measure rendering into bitmap surfaces, not display FPS. The new foreground result is a six-second run of the same overall smoothing input, at matching size and foreground focus, on the same machine; its p95 interval is about 37% shorter. It is one directional follow-up pass, not a repeated controlled trial. WebView's earlier 18.3 ms p95 remains lower.

Raw files are `artifacts/NativeGraphOptimization/before.json`, `after.json`, and `results/native-1000-optimized-1.json`. The normal preview is `artifacts/NativeGraphOptimizedPreview/CupheadTrainingApp.NativeTest.exe`. Its smoke checks passed all 16 light/dark screenshots, original averaging cases, sorted-curve interpolation parity, interrupted motion, horizontal hover, backup checks, cache/hit-target preservation, and overall partial/full pixel equivalence. No WebView assembly is referenced by the normal native preview.

## Final worker benchmark — December 1

The updated native preview draws overall strokes on one background worker. Frames include their matching axes, hover data and viewport. The queue keeps one pending request and one completed result; page/category/size changes invalidate old results. The render surfaces and interpolation scratch buffers are reused. History prefix sums are retained until data changes, and overall series are cached on demand for at most 101 slider positions in the current category/revision. The normal preview remains independent of WebView2.

On the original standard fixture, the latest C# overall-smoothing **UI callback p95 was 23.3 ms**, with 61.4 serviced callbacks/s and no intervals above 50 ms. The earlier optimized build recorded 34.0 ms; the initial baseline recorded 54.2 ms. Latest standard-run peak private memory was 165 MiB, with approximately 11.0% whole-machine CPU. The lower UI stalls now involve a memory/CPU tradeoff for caching and overlapping work; this is not a universal CPU reduction.

At the user's request, a separate stress fixture adds uneven clear counts, independent noise, oscillations, slower stretches, outliers, and clustered deaths. It has **22,420 clears and 11,393 deaths**, 2–2,000 clears per boss, and clear times from 9.82 to 470.80 seconds. Both renderers use exactly the same fixed-seed generator. The saved dataset metadata matched exactly between native and WebView runs.

| Varied-history workload | C# UI callback p95 | WebView UI callback p95 | C# CPU | WebView CPU | C# peak private memory | WebView peak private memory |
|---|---:|---:|---:|---:|---:|---:|
| Boss smoothing | 22.7 ms | 18.1 ms | 8.5% | 8.4% | 137 MiB | 443 MiB |
| Boss zoom/pan | 19.1 ms | 18.0 ms | 8.4% | 8.0% | 133 MiB | 540 MiB |
| Overall smoothing | **32.2 ms** | **18.5 ms** | 10.7% | 9.9% | **161 MiB** | **613 MiB** |
| Overall hover | 16.5 ms | 18.0 ms | 1.9% | 5.8% | 161 MiB | 601 MiB |

These are six-second stages after settling, at matching size, DPI-adjusted scale and foreground focus. They are single directional passes on the user's active desktop. No worker fallback or renderer error occurred. Cold start, live game tracking, GPU cost and monitor FPS are not measured. Standard and stress results are different workloads and are not averaged together.

Input responsiveness is not the same as graph delivery latency. In the varied overall-smoothing run, native request-to-graph-cache image age was 64.8 ms at p95; the standard run was 35.9 ms. The benchmark separately counts completed native images committed to the cache, rather than counting queued requests. Those counts can exceed monitor refresh, and the browser's SVG mutations are bucketed differently, so they must not be advertised as comparable display FPS. A matching browser request-to-image latency metric is not available.

The current outcome remains a tradeoff: C# uses about 74% less peak private memory in this stress test, while WebView still has shorter UI callback intervals under heavy overall smoothing. Native hovering uses less CPU. The worker improved responsiveness, but does not make the dense graph universally faster than WebView.

Raw reports: `artifacts/NativeGraphFast/results/native-standard-final.json`, `native-wild-final.json`, and `webview-wild-final.json`. That folder contains screenshots, a manifest, and generated CSV/JSON summaries. The runnable native preview is `artifacts/NativeGraphFastPreview/CupheadTrainingApp.NativeTest.exe`. The latest smoke run passed all 16 light/dark screenshots, interpolation/averaging parity, worker pixel equivalence, epoch reset/disposal, cache/hit-target and backup checks. All test processes closed automatically; no GitHub release was published.
