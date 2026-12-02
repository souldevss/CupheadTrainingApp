# Credits and third-party components

- The web interface is based on [souldevss/CupheadTrainingTable](https://github.com/souldevss/CupheadTrainingTable).
- The memory-reading engine was adapted from the accompanying CupheadMusicPlayer project. Its existing namespaces and source comments are retained in `Engine/`.
- Reference times, boss icons, and some sounds link to [myekul.com](https://myekul.com/).
- The card frame and death-screen portraits are Cuphead artwork by Studio MDHR. The frame was supplied by the user; portraits came from the user’s downloaded [Death Cards archive](https://www.spriters-resource.com/pc_computer/cupheaddontdealwiththedevil/asset/97983/).
- The interface font is Cuphead Vogue, bundled from the user's installed `CupheadVogue-Bold-merged.ttf` file.
- [Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/) is restored through NuGet. The optional legacy renderer and benchmark also restore [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2/); it is not a dependency of the native v1.5.0 app. Their dependencies retain their respective licenses. Direct2D and GDI+ are Windows platform components.

No new blanket license is granted over upstream source, game assets, or third-party materials by this repository. Consult the original projects and packages for their terms.
