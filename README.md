# ShinryoFM27-Origin

**100% clean-room, original** Windows x64 live save/memory editor, tactical analyzer, scouting suite, and Data Hub for Football Manager 27. Built completely from scratch under the MIT License ([LICENSE](LICENSE)).

## Architecture
- `ShinryoOrigin.Core` — Domain model (54 attributes, 48 traits, 14 positions, `PersonalityClassifier`), clean-room Win32 process memory engine (`Win32MemoryChannel` + `VirtualQueryEx`, `Fm27RuntimeScanner` PE32+ / MSVC x64 RTTI -> Vtable -> Static Root auto-calibrator, `Fm27BuildCatalog`, `Fm27LiveSession`, `TransactionLedger` Undo/Redo/MassEdit, `FreezeRegistry`), deterministic 20-club `SandboxWorldGenerator`, and isolated `%LocalApplicationData%\ShinryoFM27-Origin\` storage (`TacticVault`, `ShortlistVault` CSV/JSON, `PlayerNotesVault`, optional external `user-memory-profile.json`). Zero third-party offset tables bundled.
- `ShinryoOrigin.Analytics` — 98 distinct FM27 Player Roles & Duties (`RoleCatalog`), owned Traits fit analyzer (`TraitFitEngine`), 12 formations + `.fmf` detector, 10 official FM27 presets + 7 mentalities, 4-phase & 23-instruction deep tactics engine, `TacticsDossierExporter` (`.md`), FM27 Data Hub league benchmarks (3 hexagonal team radars, 4-quadrant Attack-vs-Defence scatter, 5 standout player cards), and Scouting/Query parser (`Wonderkids U21`, `Youth Intake U18`, `98-role Moneyball`).
- `ShinryoOrigin.Desktop` — Original Dark/Light Avalonia 11.3 desktop suite (`OriginTheme` 3-tier elevation + WCAG Light contrast + `HeroCard`, `PlayerPortraitControl` on pitch & profile + `ClubCrestControl` + live `PlayerSpotlightCard` across Players/Scouting/Staff with local FM facepack/logopack auto-resolver, attribute visual heatbars, styled Trait Toggle Cards, `MetricBar`, `DuelBar`, `TacticalPitchControl`, `PositionMapControl`, `HexRadarChart`, `LeagueScatterChart`, 2-cluster `CandidateReviewDialog`, `SquadDepthMatrix`, `LiveToolsView`, everywhere 1-v-1 player compare, Data Hub Player Analysis, full VI/EN localization, toast feedback, and unified Command Palette).

## Keyboard Shortcuts
- `Ctrl+K` — Open unified Players & Clubs Command Palette (`Enter` open, `Esc` close)
- `Ctrl+S` — Commit all pending memory edits (`Save Edits`)
- `Ctrl+Z` / `Ctrl+Y` — Undo / Redo the last memory patch
- `Ctrl+1` – `Ctrl+6` — Switch across workspace modules (`Players`, `Clubs & World`, `Squad Builder`, `Tactics & Data Hub`, `Scouting Hub`, `Live Tools`)
- `F1` — Keyboard Shortcuts & Clean-Room Architecture dialog

## Build & Test
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
.\scripts\build-release.ps1 -Version 3.2.2
```
