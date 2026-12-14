# Cuphead Training App

A Windows practice tracker for Cuphead speedruns. It records clears, deaths and playtime, then compares your times with rank targets.

[Download v1.6.3](https://github.com/souldevss/CupheadTrainingApp/releases/tag/v1.6.3) · [Release notes](release-notes/v1.6.3.md) · [Web training table](https://souldevss.github.io/CupheadTrainingTable/)

> [!CAUTION]
> Releases are unsigned. Windows SmartScreen or Smart App Control can block the executable or its DLLs.

> [!WARNING]
> This project was built with AI assistance. Bugs remain.

## Install

1. Download `CupheadTrainingApp-1.6.3-win-x64.zip`.
2. Extract the entire ZIP and open `CupheadTrainingApp.exe`.
3. Start Cuphead. The status bar shows when the tracker connects.

The download includes .NET and requires 64-bit Windows. The app uses Windows Forms, GDI+ and Direct2D. It checks for updates at startup. Use Check for updates at the top left to check manually.

## Pages

| Page | What it does |
| --- | --- |
| Training | Compare your personal best or the average of recent clears with rank targets. |
| Attempt log | View clears, deaths, playtime, averages and graphs. Open a boss or compare bosses in Overall progress. |
| Time table | Compare your personal best or recent clear average with rank targets. A dark capsule with white text marks your current rank in each row. The rank also appears beside the level name. Click a visible WR time to open its reference video. |
| Backups | Export history and settings, or import a backup to merge records. |
| How it works | Read the rank rules and inspect the rank curve. |
| King Dice | Spin the boss wheel or play the piano. |

The piano uses Q through P for white keys and the intervening number keys for black keys. Z and X change the octave. You can also use the octave buttons or hold the left mouse button and slide across notes.

In Training, select PB and click an underlined time to type your personal best directly in the row. Valid times save as you type. Enter or Tab moves to the next boss. Typed PBs are separate from recorded attempts and historical graphs, are included in backups, and improve automatically when a faster clear is recorded. Training uses the faster of the typed PB and the best recorded clear. Clearing a typed PB falls back to recorded history.

Training and Time table share the PB or recent-average selection. Rank markers also appear in Total times. Both pages hide the Residual row but include residual in Sum of best.

## Recording rules

History is separate for Legacy, 1.1+, DLC Lobber/Spread and DLC Charge/Spread.

- Legacy requires Lobber in the first slot and Roundabout in the second, with no super or charm.
- 1.1+ requires Lobber and Spread, with no super or charm.
- DLC bosses require Lobber or Charge with Spread, the Chalice charm and no super.
- Forest Follies requires only Peashooter, with no super or charm. Mausoleum has no equipment restriction.

The tracker waits when it cannot identify the game version. Equipment that violates the rules excludes the attempt. DLC Forest Follies and Mausoleum records appear in both DLC weapon categories.

## History and backups

History is stored at `%LocalAppData%\CupheadTrainingLog\training.db`. Interface settings are stored at `%LocalAppData%\CupheadTrainingLog\preferences.json`.

The automatic backup is `Backups\cuphead-training-auto-backup.json` under that directory. It refreshes at startup and every 10 minutes, replacing the previous snapshot. Use Backups, then Export all data to keep another copy or move your data to another PC.

Imports merge history and restore settings from the backup. Reimporting a backup skips matching records. Invalid records roll back the history import. Deleting all history requires a successful backup export and confirmation.

Before the first native launch changes an existing database, the app saves `Backups\training-before-native-v1.5.0.db`. Earlier native test builds used a separate history folder. Export from that build and import into the regular app to transfer its records.

## Build and verify

Install the .NET 8 SDK, then run these commands from the project root:

```powershell
dotnet build .\CupheadTrainingApp.csproj -c Release
.\scripts\Verify.ps1
dotnet run --project .\CupheadTrainingApp.csproj -c Release
```

Verification uses temporary history. It checks tracking transitions, database imports and migrations, memory reads, piano controls, graph calculations and rendering. It also checks translations and local documentation links. It does not connect to Cuphead or change production history.

To create a ZIP with .NET included:

```powershell
.\scripts\Publish.ps1 -Version 1.6.3
```

The ZIP and SHA-256 checksum are written to `artifacts/`. Publishing runs verification against the bundled executable before it writes the checksum. Diagnostic screenshots stay outside the ZIP. A version tag also needs matching notes in `release-notes/`.

Self-contained Release builds compress the managed assemblies into the executable. SQLite and the app assets remain beside it. The download still includes .NET. Trimming stays disabled because Windows Forms depends on COM marshalling that the trimmer cannot preserve safely.

DLC rank targets still need balancing. Live tracking must also be checked against supported Cuphead builds after changes to game-memory handling.

[Architecture and checks](NativeUI/README.md) · [Third-party credits](THIRD-PARTY-NOTICES.md)
