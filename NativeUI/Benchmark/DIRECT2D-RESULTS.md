# Direct2D follow-up — 1 December 2026

This follows the historical GDI/WebView comparison in [RESULTS.md](RESULTS.md). The v1.5.0 default is native C#, as requested; these measurements do not establish a universal speed advantage over WebView.

The Overall Progress plot uses a hardware HWND Direct2D target, cached geometry, partial texture uploads, and a coalesced one-shot presentation timer capped to the detected display refresh rate. Other interface sections retain cached GDI+ rendering. Failure to create the hardware target falls back to the GDI worker. There is no software Direct2D/WARP performance claim.

The deterministic wild fixture contains 22,420 clears and 11,393 deaths across 20 bosses, with 2–2,000 clears per boss. Two foreground runs per renderer before presentation pacing measured:

| Mean of two runs | GDI worker | Direct2D, unpaced |
| --- | ---: | ---: |
| UI callback interval p95 | 33.6 ms | 24.8 ms |
| Whole-machine CPU | 10.4% | 8.4% |
| Peak private memory | 138 MiB | 169 MiB |

A subsequent **single** valid paced Direct2D run measured 18.6 ms callback p95, 6.2% CPU, 175 MiB peak private memory, and 57.9 graph submissions/second on a 60 Hz display. It is a promising follow-up, not a repeated paired result. Repeat benchmarking was interrupted. App-attributed GPU use before pacing was about 19% on the busiest engine; no validated paced GPU estimate is claimed.

UI callback intervals, graph cache commits, and GPU submissions are different metrics. None measures DWM/display FPS or input-to-photon latency. GPU engine attribution excludes the shared Desktop Window Manager and cannot establish total graphics cost.

Raw local files: `artifacts/Direct2DComparison/results/{gdi-short-1,gdi-short-2,direct2d-short-1,direct2d-short-2}.json`, `artifacts/Direct2DPaced/results/paced-direct2d-1.json`. These generated files are excluded from Git. The final hardware correctness check is `artifacts/NativeReleaseBench/results/native-release-validation.json`; every stage used hardware Direct2D with no renderer error. Validation stages are correctness checks, not performance comparisons.
