<div align="center">

# ShinryoFM27-Origin `v3.9.4`

**Clean-Room Windows x64 Live Memory Editor, 3-Axis Tactical & Trait Advisor, Scouting Workbench, Data Hub & Regen Studio for Football Manager 27**

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0EA5E9.svg)](#quick-start--build)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#quick-start--build)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#visual-screen-tour)
[![Tests](https://img.shields.io/badge/Tests-54%20Passing-22C55E.svg)](#quick-start--build)

[English](README.md) · [Tiếng Việt](README.vi.md)

</div>

---

## Why ShinryoFM27-Origin?

Most conventional FM editors treat a save file like a flat spreadsheet—you change numbers blindly, hope the game memory hasn't moved, and switch between multiple disconnected tools to scout players, test tactics, or check traits.

**ShinryoFM27-Origin** unifies a **fail-closed live RAM engine**, a **Pure-Editor Studio**, a **3-axis tactical & trait intelligence engine**, a **league-wide Data Hub**, a **98-role Squad Builder**, a **Moneyball Scouting Workbench**, and a **Wonderkid/Regen Studio** inside one fast, modern, zero-paywall native Windows x64 application.

Built 100% from scratch under the MIT License with **zero bundled third-party offset tables** and an offline **20-club Sandbox Demo mode** so every analytical screen works even without the game running.

---

## What Sets It Apart from Conventional FM Utilities

| Dimension | Conventional FM Editors & Scouters | **ShinryoFM27-Origin v3.9.4** |
| :--- | :--- | :--- |
| **Attribute Editing** | Edit raw 1–20 boxes blindly with no CA impact visibility | **Pure-Editor Studio**: live **Recommended CA (RCA)** estimator, **98-Role Budget Rebalancer** (shifts attributes into role primaries without inflating CA), **Surgical Clone DNA**, inline **`+N`/`-N` Delta Ghosting**, per-tab dirty counters (`•N`), and **Right-Click Field Revert** |
| **Preferred Feet (1–20)** | Read-only display or basic Left/Right flag toggle | Full interactive **1–20 Left & Right Foot familiarity sliders/inputs** with 4 one-click presets (`20/20 Either`, `20/12 Left`, `12/20 Right`, `Swap L ↔ R`) synced live to Hero & Trait advice |
| **Player Traits (63)** | Static checkboxes or generic textbook lists | **3-Axis Trait Engine**: auto-syncs to player's real **Active Tactics slot & role** (`Starter XI` / `Backup`), enforces **Attribute Gates & Foot Familiarity checks** (auto-demotes weak traits like `Long Flat Throw` when `LongThrows < 13`), scores **all 11 FM27 Presets + 7 Mentalities**, and sorts by **FitScore (0–99)** for 1-click `+ Add Top 4 Fitting` |
| **Squad What-If Testing** | Commit real transfers/edits just to see XI impact | **"Test in XI" Simulation**: drop any club or scouted target into your live formation without touching RAM, see exact **Overall / Attack / Midfield / Defence delta**, and keep a **Global 2-Slot Compare Tray (`Pin A/B`, `Ctrl+D`)** across all screens |
| **Memory Write Safety** | Direct overwrite on edit; hard to undo multi-field changes; risk of stale pointer corruption or silent save failures | **Staging Ledger + Live Diff Inspector**: inspect every byte before `Ctrl+S`, **fail-closed `MemoryTargetGuard`** entity-ID verification on every write, explicit refusal of RAM false-commits if FM27 closes, and **atomic Batch Undo/Redo (`Ctrl+Z` / `Ctrl+Y`)** across attributes, feet, traits, contracts, and club finances |
| **Matchday Prep & Freeze** | Manual heal per player; freezes break after save reload/day pass | **Matchday Ready Top 18 + Self-Rebinding Freeze**: 1-click heals & maxes morale/sharpness for Starting XI + 7 bench stars; pressing `F5` automatically rebinds live freeze addresses via `PersonSubobjectAddress` while keeping your current open Player Tabs intact |
| **Memory Discovery** | Depends on static third-party pointer tables breaking every patch | Clean-room **PE32+ / MSVC x64 RTTI & Vtable Auto-Calibrator** (`Fm27RuntimeScanner`) + **self-healing live GameDate resolver** via contract timeline clustering |
| **Tactics & Data Hub** | Separate third-party tactic planners or in-game-only charts | **98 unique FM27 roles**, 12 formations + `.fmf` detector, **4-Phase / 23-Instruction Deep Analysis**, `.md` Tactical Dossier export, **3 Hexagonal Team Radars vs League Avg**, and **Attack-vs-Defence League Scatter** |
| **Localization & Theme** | English-only legacy UI or crowded multi-window forms | Native live **English / Vietnamese** switcher, **Dark & WCAG Light themes**, auto-resolved local FM facepack/logopack graphics, and unified **`Ctrl+K` Command Palette** |
| **Distribution & License** | Closed-source, ad-supported, or paid tier locks | **100% Free & MIT Open Source**, single self-contained portable `.exe`, zero telemetry, isolated app storage in `%LocalApplicationData%\ShinryoFM27-Origin\` |

---

## Visual Screen Tour

### 1. Players Browser, Smart Query Parser & Spotlight Card
Search across the entire loaded world (`st u21 ca>140 milan`), inspect a 6-axis hexagonal Spotlight Card + Top 3 Role gauges, pin comparison targets, or trigger Batch Mass Edits.
![Players Browser](docs/screenshots/01-players-browser.png)

### 2. Pure-Editor Studio (`CA/PA`, Role Rebalancer, Delta Ghosting & Compare Tray)
Real-time **Recommended CA**, 1-click **Rebalance for Role**, inline `+3` delta ghosting, tab dirty indicators (`•1`), atomic **Undo (`Ctrl+Z`) / Redo (`Ctrl+Y`)**, global **`A vs B` Compare Tray**, and live Freeze counter.
![Player Studio Editor](docs/screenshots/02-player-studio-editor.png)

### 3. Interactive 14-Position Pitch Map & 1–20 Left/Right Foot Editor
Click any pitch node or slider to edit all 14 positional familiarity ratings plus granular **Left/Right Foot familiarity (1–20)** with instant `20/20`, `20/12`, `12/20`, and `Swap L ↔ R` presets.
![Positions and Feet](docs/screenshots/03-positions-and-feet.png)

### 4. 3-Axis Trait Intelligence (`Player Attributes + 11 Presets/Mentality + Active Tactics Sync`)
Automatically detects where the player plays in your active formation (`Starter XI · DR · FB (S) · Gegenpress · Positive`), ranks all 63 traits by composite **`FitScore` (0–99)**, demotes traits lacking prerequisite attributes or preferred foot, and adds the top non-conflicting traits in one click.
![3-Axis Trait Advisor](docs/screenshots/04-traits-3axis-advisor.png)

### 5. Squad Builder (98 Roles) & "Test in XI" What-If Simulation
Evaluate Starting XI & bench depth across 98 distinct FM27 roles, inspect trait conflicts on the pitch, load `.fmf` files, prep **Matchday Ready Top 18**, or simulate signing a target player right into your XI.
![Squad Builder Sim](docs/screenshots/05-squad-builder-sim.png)

### 6. Deep FM27 Tactics (4 Phases, 14 In-Possession & 9 Out-of-Possession Instructions)
Diagnose squad tactical bottlenecks across buildup, progression, final third, and out-of-possession phases, flag role/stamina/trait mismatches by name, and export a full Markdown Tactical Dossier.
![Tactics Deep Analysis](docs/screenshots/06-tactics-deep-analysis.png)

### 7. FM27 Data Hub — Team Hex Radars & League Attack-vs-Defence Scatter
Benchmark your club against league averages across 3 team radar profiles (Overall, Attack, Defence) and visualize every club in the division on the 4-quadrant Attack-vs-Defence scatter plot.
![Data Hub League Visuals](docs/screenshots/07-datahub-league-visuals.png)

### 8. Scouting Hub & Squad Succession Planner
Filter by real attributes, hidden consistency/important matches/injury proneness/versatility, all 63 traits, contract expiry, and asking price—scored directly against your active XI starter in that slot.
![Scouting Workbench](docs/screenshots/08-scouting-workbench.png)

### 9. Clubs, Finances, Facilities & Staff Editor
Edit club balances, transfer/wage budgets, ticket prices, training/youth facilities, academy coaching, recruitment, reputation, and inspect club financial risk audits & expiring contracts.
![Clubs and World](docs/screenshots/09-clubs-and-world.png)

### 10. Regen / Newgen & Make Wonderkid Studio
Generate or track U18/U21 wonderkids, compare Golden Generation intakes, or apply curated **Make Wonderkid / Legend DNA** templates to academy prospects.
![Regen Wonderkid Studio](docs/screenshots/10-regen-wonderkid-studio.png)

### 11. Accessible WCAG Light Theme & Native Bilingual UI (`EN / VI`)
Switch seamlessly between **Dark Tactical** and **Light WCAG** modes, or toggle **English / Vietnamese** without losing your workspace state.
![Light Theme](docs/screenshots/11-light-theme.png)

---

## Architecture

| Project | Responsibilities |
| :--- | :--- |
| `ShinryoOrigin.Core` | Domain entities (`PlayerEntity`, 54 `Attr`, 63 `TraitFlag`, 14 `PositionSlot`, 8 `PersonalityTrait`, `ContractClause`, `ClubEntity`, `StaffEntity`, `StadiumEntity`, `NationEntity`, `CompetitionEntity`), `Win32MemoryChannel` + `VirtualQueryEx`, clean-room `Fm27RuntimeScanner` (PE32+ / MSVC x64 RTTI & Vtable resolver), `Fm27LiveSession` with fail-closed `MemoryTargetGuard`, `TransactionLedger` (Batch Undo/Redo, Diff staging, `MassEditEngine`), `FreezeRegistry`, and isolated `%LocalApplicationData%\ShinryoFM27-Origin\` vaults. |
| `ShinryoOrigin.Analytics` | `RoleCatalog` (98 unique FM27 roles), `RoleEvaluator`, `TraitFitEngine` (3-axis attributes/foot + 11 presets + 7 mentalities + active tactics sync), `AttributeStudioEngine` (RCA estimator, role budget rebalancer, surgical Clone DNA), `FormationCatalog` (12 formations + `.fmf` probe), `TacticsEngine`, `LeagueDataHubEngine`, `TacticsDossierExporter`, and `ScoutingWorkbenchEngine`. |
| `ShinryoOrigin.Desktop` | Cross-thread safe Avalonia 11.3 UI (`OriginTheme`, custom Skia/Drawing visuals `HexRadarChart`, `LeagueScatterChart`, `TacticalPitchControl`, `PositionMapControl`, `MetricBar`, `DuelBar`, `PlayerPortraitControl`, `ClubCrestControl` with local facepack/logopack auto-resolver), multi-tab Player Studio, Diff Inspector, Live Tools diagnostics, and localized VI/EN resources. |
| `ShinryoOrigin.Tests` | 54 xUnit unit, synthetic RAM, analytics, and headless Avalonia UI layout/visual verification tests. |

---

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Ctrl+K` | Open unified **Players & Clubs Command Palette** |
| `Ctrl+S` | **Commit staged edits** to live FM27 memory (or sandbox ledger) |
| `Ctrl+Z` / `Ctrl+Y` | Atomic **Undo / Redo** |
| `Ctrl+D` | **Pin / Compare** active player in Global A/B Compare Tray |
| `Ctrl+1` – `Ctrl+7` | Switch modules (`Players`, `Clubs`, `Squad Builder`, `Tactics & Data Hub`, `Scouting`, `Regen Studio`, `Live Tools`) |
| `F5` | **Reload live FM27** world while preserving current section & open player tabs |
| `F1` | Open Help & Shortcuts overlay |

---

## Quick Start & Build

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) (only required when building from source; packaged releases are self-contained)

### Build & Run Tests
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
```

### Package Standalone Portable Release
```powershell
.\scripts\build-release.ps1 -Version 3.9.4
```
Produces a self-contained single-file executable in `dist\ShinryoFM27-Origin\ShinryoFM27-Origin.exe` (or `dist\ShinryoFM27-Origin-v3.9.4\`) plus `dist\ShinryoFM27-Origin-v3.9.4-win-x64.zip` and `SHA256SUMS.txt`.

### Live Usage Safety Note
- Supports **Sandbox Demo** mode immediately with zero setup.
- For **live FM27 RAM editing**, launch Football Manager 27 and load a save, then open **ShinryoFM27-Origin**. Pending edits stay safely staged until you press `Ctrl+S` / **Save to Game**, and can be reviewed or reverted individually in the **Diff Inspector** or atomically via **Undo (`Ctrl+Z`)**.

---

## License

Released under the [MIT License](LICENSE).
