# ShinryoFM27-Origin

**100% clean-room, original** Windows x64 live save/memory editor, tactical analyzer, and Data Hub suite for Football Manager 27. Built from scratch under the MIT License ([LICENSE](LICENSE)).

## Architecture
- `ShinryoOrigin.Core` — Domain model (54 attributes, 48 traits, 14 positions), clean-room Win32 process memory engine (`Win32MemoryChannel`, `Fm27RuntimeScanner` PE32+/MSVC RTTI scanner, `Fm27BuildCatalog`, `Fm27LiveSession`, `TransactionLedger` Undo/Redo/MassEdit), deterministic `SandboxWorldGenerator`, and isolated `%LocalApplicationData%\ShinryoFM27-Origin\` storage (`TacticVault`, `ShortlistVault`, optional external `user-memory-profile.json`). Zero third-party offset tables bundled.
- `ShinryoOrigin.Analytics` — 98 distinct FM27 Player Roles & Duties (`RoleCatalog`), owned Traits fit analyzer (`TraitFitEngine`), 12 formations + `.fmf` detector, 10 official FM27 presets + 7 mentalities, 4-phase & 23-instruction deep tactics engine, FM27 Data Hub league benchmarks (3 hexagonal team radars, Attack-vs-Defence scatter, 5 standout player cards), and Scouting/Query parser.
- `ShinryoOrigin.Desktop` — Original dark-tactical Avalonia 11.3 desktop UI (`MetricBar`, `DuelBar`, `TacticalPitchControl`, `HexRadarChart`, `LeagueScatterChart`, 2-cluster `CandidateReviewDialog`, full VI/EN & Dark/Light switch).

## Build & Test
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
.\scripts\build-release.ps1 -Version 1.0.0
```
