<div align="center">

# ShinryoFM27-Origin `v3.11.1`

**Clean-Room Windows x64 & macOS (Apple Silicon / Intel) Live Memory Editor (Desktop + FM Touch USB), 3-Axis Tactical & Trait Advisor, Scouting Workbench, Data Hub & Interactive Bilingual Onboarding Suite for Football Manager 27**

[![Download Latest Release](https://img.shields.io/badge/DOWNLOAD_LATEST-v3.11.1_(.exe_%2F_.app)-22C55E?style=for-the-badge)](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/latest)

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20macOS%20arm64%2Fx64-0EA5E9.svg)](#quick-download-no-coding--no-net-required)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#for-developers-build-from-source)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#step-by-step-visual-screen-guide)
[![Tests](https://img.shields.io/badge/Tests-101%20Passing-22C55E.svg)](#for-developers-build-from-source)

[English](README.md) · [Tiếng Việt](README.vi.md)

</div>

---

## ⬇️ Quick Download (No Coding / No .NET Required)

> [!IMPORTANT]
> **Do NOT click the green `<> Code → Download ZIP` button above!**  
> That button only downloads raw `.cs` source code for programmers — **there is NO `.exe` or Mac app inside it.**  
> Pick your device directly from the table below (or open **[Releases](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/latest)** on the right sidebar).

| Your Computer | Which File to Download | How to Run (30 Seconds) |
| :--- | :--- | :--- |
| **Windows 10 / 11 (64-bit PC / Laptop)** | **[`ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe)** *(Recommended — Single `.exe`)*<br>or **[`ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip)** *(ZIP archive)* | Double-click `.exe` to run immediately (no `.NET` install needed). If Windows SmartScreen appears, click **More info → Run anyway**. |
| **MacBook Apple Silicon (M1 / M2 / M3 / M4, 2020+)** | **[`ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip)** | Unzip → drag **`ShinryoFM27-Origin.app`** to **Applications**.<br>First-time unlock (unsigned app): run `xattr -cr /Applications/ShinryoFM27-Origin.app` in Terminal once. |
| **MacBook Intel (2019 & older)** | **[`ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip)** | Same steps: unzip → drag to **Applications** → run `xattr -cr /Applications/ShinryoFM27-Origin.app` once if macOS warns. |

> **Not sure which MacBook file to pick?** Click the **Apple logo (``)** top-left → **About This Mac**: if **Chip** says `Apple M1 / M2 / M3 / M4` pick **AppleSilicon**; if **Processor** says `Intel` pick **Intel-OldMac**.

---

## Why ShinryoFM27-Origin?

Most conventional FM utilities behave like static spreadsheets—you tweak numbers blindly without knowing the CA impact, struggle to discover shortcuts, risk stale memory corruption when advancing in-game days, and jump between separate programs for editing, tactics, and scouting.

**ShinryoFM27-Origin** brings a **fail-closed live RAM engine** (supporting both **FM27 Desktop** and **FM Touch USB**), a **Pure-Editor Studio**, a **3-axis tactical & trait intelligence engine**, a **98-role Squad Builder with What-If Simulation**, a **league-wide Data Hub**, a **Moneyball Scouting Workbench**, a **Regen/Wonderkid Studio**, and an **in-app bilingual 11-Screen Step-by-Step Guide** into portable native executables for **Windows x64 (`.exe`) and macOS Apple Silicon / Intel (`.app`)**.

Built 100% from scratch under the MIT License with **zero bundled third-party offset tables** and an offline **20-club Sandbox Demo mode**.

---

## What Sets It Apart from Conventional FM Utilities

| Dimension | Conventional FM Editors & Scouters | **ShinryoFM27-Origin v3.11.1** |
| :--- | :--- | :--- |
| **Desktop ↔ FM Touch USB Mode** *(Improved in `v3.11.1`)* | Desktop-only tools with no iPad/Android workflow | **Non-hijacking Start Hub Mode Picker** (Desktop & FM Touch cards stay open until you choose) + **1-Click Desktop ↔ FM Touch Switch** + **Guided USB Mobile Hub**: auto-detects plugged-in **Android** (ADB Root / ADB Forward + GDB-RSP, including Android 10–15 `extractNativeLibs="false"` APKs) & **iOS / iPadOS** (Apple `usbmuxd` / `pymobiledevice3` / `iproxy` with `jGetLoadedDynamicLibrariesInfos` JSON) with 4 live readiness lights, 1-click smart CTA, copyable setup commands, async non-blocking USB RAM writes, and isolated `touch-android-profile.json` / `touch-ios-profile.json` ABI profiles *(see [Section 13](#13-fm-touch-usb-live--how-to-load-edit--save-game-android--ios) for save/load flow)* |
| **Attribute Editing** | Edit raw 1–20 boxes blindly with no CA impact visibility | **Pure-Editor Studio**: live **Recommended CA (RCA)** estimator, **98-Role Budget Rebalancer** (shifts surplus points into core role primaries without inflating CA), **Surgical Clone DNA**, inline **`+N`/`-N` Delta Ghosting**, per-tab dirty counters (`•N`), and **Right-Click Field Revert** |
| **Positions & Preferred Feet** | Type 14 numbers manually; basic Left/Right flag | **1-Click `20 ↔ 1` Position Code Toggles** (click any badge like `ST`, `AMC`, `DR` to flip between `20` and `1`), interactive **2D Pitch Map**, and **1–20 Left/Right Foot familiarity sliders** with 4 instant presets (`20/20 Either`, `20/12 Left`, `12/20 Right`, `Swap L ↔ R`) |
| **Player Traits (63)** | Static checkboxes or generic textbook lists | **3-Axis Trait Engine**: auto-syncs to player's real **Active Tactics slot & role** (`Starter XI` / `Backup`), enforces **Attribute Gates & Foot Familiarity checks** (auto-demotes weak traits with reasons), scores **all 11 FM27 Presets + 7 Mentalities**, and sorts by **FitScore (0–99)** for 1-click `+ Add Top 4 Fitting` |
| **Squad What-If Testing** | Commit real transfers/edits just to see XI impact | **"Test in XI" Simulation**: drop any club or scouted target into your live formation without touching RAM, inspect exact **Overall / Attack / Midfield / Defence delta**, and keep a **Global 2-Slot Compare Tray (`Pin A/B`, `Ctrl+D`)** everywhere |
| **Memory Write Safety** | Direct overwrite on edit; fragile undo; risk of stale pointer corruption or false saves after game closes | **Staging Ledger + Live Diff Inspector**: inspect every byte before `Ctrl+S`, **fail-closed `MemoryTargetGuard`** entity-ID verification on every write, explicit refusal of RAM false-commits if FM27 closes, and **atomic Batch Undo/Redo (`Ctrl+Z` / `Ctrl+Y`)** across attributes, feet, traits, contracts, and club finances |
| **Matchday Prep & Freeze** | Manual heal per player; freezes break after save reload/day pass | **Matchday Ready Top 18 + Self-Rebinding Freeze**: 1-click prepares Starting XI + 7 bench stars at 100% fitness/morale; pressing `F5` automatically rebinds freeze addresses via `PersonSubobjectAddress` without losing open Player Tabs |
| **Memory Discovery** | Depends on static third-party pointer tables breaking every patch | Clean-room **PE32+ (MSVC x64) & Mach-O 64-bit (Itanium ABI)** RTTI & Vtable Auto-Calibrator + **self-healing live GameDate resolver** via contract timeline clustering |
| **Tactics & Data Hub** | Separate third-party tactic planners or in-game-only charts | **98 unique FM27 roles**, 12 formations + `.fmf` detector, **4-Phase / 23-Instruction Deep Analysis**, `.md` Tactical Dossier export, **3 Hexagonal Team Radars vs League Avg**, and **Attack-vs-Defence League Scatter** |
| **Bilingual Onboarding** | Steep learning curve with hidden features | **First-Launch Vietnam / USA Flag Picker** + Always-accessible **Start Hub / Footer Flag Switcher** (`Tiếng Việt` / `English`, right-click / `F1` to re-open full flags) + Built-in **3-Step Bilingual 11-Screen Interactive Guide** |
| **Distribution & License** | Closed-source, ad-supported, or paid tier locks | **100% Free & MIT Open Source**, self-contained portable **Windows `.exe` & macOS `.app`**, isolated vaults (`%LocalApplicationData%\ShinryoFM27-Origin\` / `~/Library/Application Support/ShinryoFM27-Origin/`) |

---

## Step-by-Step Visual Screen Guide

*(All workspace screenshots below show the English UI. On launch, choose **Vietnam (`Tiếng Việt`)** or **United States (`English`)** directly from the two-flag selector, on the Start Hub header, or anytime from the footer flag pill / `F1` menu.)*

### 0. Language Selection & Non-Hijacking Start Mode Picker
![First-Launch Language Picker](docs/screenshots/00-language-picker.png)

**Step-by-Step Walkthrough:**
1. On first launch, a two-flag modal prompts you to pick **Vietnam (`Tiếng Việt`)** or **United States (`English`)**.
2. On every subsequent launch, the Start Hub calmly waits on screen with inline **`Tiếng Việt` | `English`** flag buttons and clickable **Desktop** / **FM Touch USB** cards showing live readiness pills (`✓ FM27 detected` / `USB Ready ✓`)—it never auto-dismisses before you pick your mode.
3. Switch languages anytime without restarting via the **`Tiếng Việt` / `English`** flag pill in the bottom-right footer (right-click it or press **`F1`** to re-open the full 2-Flag picker).

---

### 1. Players Browser, Smart Search & Batch Mass Edit
![Players Browser](docs/screenshots/01-players-browser.png)

**Step-by-Step Walkthrough:**
1. Type smart multi-condition queries into the search bar (e.g. `st u21 ca>140 milan`) or click instant chips (**U21 Wonderkids**, **Superstars CA ≥ 165**, **PA ≥ 175**).
2. **Single-click** any row to view its live **6-axis Spotlight Radar**, Top 3 FM27 Role gauges, and quick actions on the right panel.
3. **Double-click** any row (or click **Open Profile**) to launch a dedicated Player Studio Tab—and hold `Ctrl` / `Shift` on multiple rows to apply Batch Mass Edits (**Heal + 100%**, **Match CA = PA**, **+2 All Attributes**).

---

### 2. Pure-Editor Studio (`Attributes`, `Recommended CA`, `Rebalance` & `Clone DNA`)
![Player Studio Editor](docs/screenshots/02-player-studio-editor.png)

**Step-by-Step Walkthrough:**
1. Adjust attributes directly on screen and watch **Rec CA** update live; click **Sync CA → Rec** to match official CA to true attribute strength without guesswork.
2. Click the role button (e.g. **Focus Role Budget (AF (A))**) to automatically trim surplus off-role points (like excess Long Throws) and funnel them into core role primaries.
3. Every staged edit displays **`+N` / `-N` Delta Ghosting** and increments the tab dirty badge (`•1`). **Right-click any attribute row** and choose **Revert Field** to undo just that stat, or click **Clone DNA…** to copy role DNA from a mentor safely.

---

### 3. Interactive 14-Position Pitch Map & 1–20 Left / Right Foot Editor
![Positions and Feet](docs/screenshots/03-positions-and-feet.png)

**Step-by-Step Walkthrough:**
1. **Click any Position Code button (`ST`, `AMC`, `DR`, `WBR`, `MC`…)** to instant-toggle **`20 ↔ 1`** (`Natural ↔ Unfamiliar`) — click a `20` position once to turn it off to `1`, or click it again to flip right back to `20`!
2. You can also click nodes directly on the **2D Pitch Map**, type `1–20` values manually, or click quick presets (**Front 3**, **Midfield Trio**, **Back Line**, **Wingbacks**, **All 14 = 20**).
3. In **PREFERRED FEET (1–20)** above the grid, tune Left/Right foot familiarity individually (live 5x RAM scale) or click the 4 quick presets (**Both Feet 20/20**, **Left 20/12**, **Right 12/20**, **Swap L ↔ R**)—all atomically undoable via **`Ctrl+Z`**.

---

### 4. 3-Axis Trait Intelligence (`Player Attributes + 11 Presets/Mentality + Active Tactics Sync`)
![3-Axis Trait Advisor](docs/screenshots/04-traits-3axis-advisor.png)

**Step-by-Step Walkthrough:**
1. Read the green **`⚡ Synced Tactics`** banner—the workbench automatically locks onto the player's real active formation slot, Role, Tactical Style, and Mentality (e.g. `4-2-3-1 · Starter XI · DR · FB (S) · Gegenpress · Positive`).
2. Inspect each card's composite **`FitScore` (0–99)** and attribute readiness explanations (traits missing prerequisite stats or weak foot automatically show an amber **`↓ Attribute gate`** note instead of being blindly recommended).
3. Click **`+ Add Top 4 Fitting`** to equip the top 4 non-conflicting traits by `FitScore`, click **Remove Conflicts** to strip clashing traits, or override dropdowns manually and click **`↺ Sync Active Tactics`** to snap back.

---

### 5. Squad Builder (98 Roles) & "Test in XI" What-If Simulation
![Squad Builder Sim](docs/screenshots/05-squad-builder-sim.png)

**Step-by-Step Walkthrough:**
1. Click any player token on the 2D pitch to view ranked replacements, Trait Synergy pills, and customize that exact slot's Role & Duty from **98 distinct FM27 roles**.
2. Switch to **Squad Depth Matrix (11 Slots)** at top-right to audit starter vs backup strength across every position, or load `.fmf` files from your computer.
3. Click **Matchday Top 18** before key fixtures, or click **Test in XI** from any player/scout report to trigger the top **WHAT-IF XI SIM** banner showing exact `+Δ Overall` impact without altering your save.

---

### 6. Tactics Rating & Deep FM27 Analysis (4 Phases & 23 Instructions)
![Tactics Deep Analysis](docs/screenshots/06-tactics-deep-analysis.png)

**Step-by-Step Walkthrough:**
1. Select **Your XI** formation/preset/mentality and any **Opponent** club in the header bar to compare line ratings and radar shapes in **Head to Head**.
2. Inspect **Improvements** & **Full XI & Bench** (every slot runs a style- + mentality-aware Traits Audit, and missing backups link directly to Scouting via `+ Find backup →`).
3. Drill into **FM27 Deep Analysis** for **4 Phases** (Build-up, Progression, Final Third, Out of Possession) + interactive **23 Tactical Instructions**, then click **Export Dossier (`.md`)** at top-right.

---

### 7. FM27 Data Hub — Team Hex Radars & League Attack-vs-Defence Scatter
![Data Hub League Visuals](docs/screenshots/07-datahub-league-visuals.png)

**Step-by-Step Walkthrough:**
1. Inside **Tactics & Data Hub**, open **FM27 Deep Analysis & Data Hub → Data Hub · League Visuals**.
2. Review **Team Overview**, **Team Attack**, and **Team Defence** hexagonal radars comparing your active XI directly against the League Average.
3. Inspect the **Attack-vs-Defence Scatter Plot** below to see how every club in the division ranks, or click **Data Hub · Player Analysis** to compare individual stars against positional league peers.

---

### 8. Scouting Hub & Global 1v1 Compare Tray (`Pin A/B`, `Ctrl+D`)
![Scouting Workbench](docs/screenshots/08-scouting-workbench.png)

**Step-by-Step Walkthrough:**
1. Use 1-click presets (**U21 Wonderkids**, **Expiring ≤ 6m**, **Pressing Monsters**, **Big Match Stars**) or expand **Advanced Filters** to query real attrs, hidden **Consistency / Big Matches / Injury Proneness**, all **63 Traits**, and contracts.
2. Click any target to inspect the right-hand **FM27 Scout Report** graded directly against your active starter (`+Δ score`, Pros & Cons).
3. Switch tabs for **Squad Planner**, **Analytics & Scatter**, and **Shortlists**, or click **Pin A/B** (`Ctrl+D`) anywhere to launch the global 1v1 duel comparison modal.

---

### 9. Clubs, Finances, Facilities, Contracts & Staff Editor
![Clubs and World](docs/screenshots/09-clubs-and-world.png)

**Step-by-Step Walkthrough:**
1. Pick any club from the left selector (or press `Ctrl+K` to jump straight to a club) to inspect financial health, wage payroll, and expiring contracts.
2. Edit Balance, Transfer Budget, Wage Budget, Matchday Ticket Price, and **1–20 Facilities / Youth Coaching / Recruitment** ratings directly.
3. Use club-wide mass tools (**Heal Whole Squad**, **Max Morale Squad (20)**, **Extend Expiring (+2y)**, **Match CA = PA (U21)**)—all fully synced with open player tabs and Tactical ratings.

---

### 10. Regen / Newgen & Make Wonderkid Studio
![Regen Wonderkid Studio](docs/screenshots/10-regen-wonderkid-studio.png)

**Step-by-Step Walkthrough:**
1. Track global **U18 / U21 intakes** or run a **Golden Generation** preview scan on any club's youth ranks.
2. Switch to **Make Wonderkid…** (or open it directly from any Player Profile header) to apply tiered potential/legendary DNA templates cleanly.
3. Review every staged attribute, foot, position, contract, and trait edit in the bottom **`N unsaved patch(es) ▴` Live Diff Inspector** before committing with **`Ctrl+S`**.

---

### 11. Accessible WCAG Light Theme & Seamless `EN / VI` Switcher
![Light Theme](docs/screenshots/11-light-theme.png)

**Step-by-Step Walkthrough:**
1. Click **Dark / Light** in the bottom-right footer to toggle between high-clarity **Dark Tactical** and **WCAG Light** themes cleanly with zero visual artifacts.
2. Click **EN / VI** right beside it to switch the entire app (including all 98 role names, 63 traits, tooltips, and Tactical Dossier exports) between English and Vietnamese immediately.
3. Click **Faces/Logos…** to point to your local FM graphics pack—auto-indexed instantly across all pitches, lists, and Scout Reports.

---

### 12. Built-In Bilingual 11-Screen Step-by-Step Guide
![Onboarding Screen Guide](docs/screenshots/12-onboarding-screen-guide.png)

**Step-by-Step Walkthrough:**
1. Click **Guide** (`Hướng dẫn`) in the bottom-right footer (or press **`F1` → Open Interactive Guide (11 Screens)**) anytime inside the app.
2. Toggle **`🌐 English → VI`** right inside the Guide header to switch walkthrough instructions between English and Vietnamese on the fly.
3. Click any of the **11 Screen Pills** (including **`11. FM Touch (USB)`**), read the numbered steps and **💡 Pro Tip**, then click **Open Screen →** to jump straight into that module.

---

### 13. FM Touch USB Live — How to Load, Edit & Save Game (Android & iOS)

*(FM Touch USB mode edits **live RAM while FM Touch is running** — just like Desktop mode, it does **not** open `.fm` / `.fmt` files from disk.)*

1. **Load Save First on Your Phone / iPad:**
   - Open **FM Touch** on Android or iPhone/iPad and **load directly into your save game** *(do not stay on the Main Menu, which has 0 loaded players)*.
   - Plug in your USB cable:
     - **Android:** Enable **USB Debugging** and tap **Allow** on the device. Root (`su`) connects directly; non-root/GDB uses `adb forward` + `gdbserver` (ready-to-copy commands are shown inside **Live Tools → USB Mobile Hub**).
     - **iOS / iPadOS:** Tap **Trust This Computer** (on Windows, ensure **Apple Devices / iTunes** is installed so `usbmuxd` runs), then start an authorized `debugserver` / `pymobiledevice3` / `iproxy` session.
2. **Switch to FM Touch Mode & Connect:**
   - Pick **FM Touch · USB Live** on the Start Hub (or use the **Desktop ↔ FM Touch** switch in the bottom footer / top bar).
   - Click **Connect USB (FM Touch)** (or **Open USB Mobile Hub →** to verify the 4 readiness lights and connect in 1 click).
   - First-time calibration builds an isolated ABI profile (`touch-android-profile.json` or `touch-ios-profile.json`) without affecting your Desktop profile.
3. **Edit & Write to RAM (`Save to FM Touch`):**
   - Edit players, attributes, positions, traits, clubs, tactics, or Wonderkids on your PC/Mac.
   - Edits remain safely staged (`N unsaved patches`, atomic `Ctrl+Z` / `⌘Z` Undo) until you click **Save to FM Touch** (`Ctrl+S` / `⌘S`), which writes asynchronously over USB without freezing the UI.
4. **Save Permanently Inside FM Touch (Crucial!):**
   - **DO NOT reload an older save** on your phone/iPad after saving to RAM (reloading from disk overwrites RAM with old stats).
   - Simply **switch tabs/screens inside FM Touch** (e.g., Profile → Squad → Profile) to see all edited stats updated immediately, then open FM Touch's in-game **Save Game** menu to write your updated save permanently to device storage.
   - When you advance in-game days on your device, press **`F5`** (`⌘R` on macOS) in ShinryoFM27-Origin to reload fresh RAM before making more edits; if the cable disconnects, replug it and press **`F5`**.

---

## Architecture

| Project | Responsibilities |
| :--- | :--- |
| `ShinryoOrigin.Core` | Domain entities (`PlayerEntity`, 54 `Attr`, 63 `TraitFlag`, 14 `PositionSlot`, 8 `PersonalityTrait`, `ContractClause`, `ClubEntity`, `StaffEntity`, `StadiumEntity`, `NationEntity`, `CompetitionEntity`), `Win32MemoryChannel` + `MacOsMemoryChannel` (Mach VM) + `AdbRootMemoryChannel` + `GdbRspMemoryChannel` + `UsbmuxdClient`, clean-room `Fm27RuntimeScanner` (PE32+ MSVC x64, Android ELF64 `extractNativeLibs="false"` APK probing, iOS Mach-O 64-bit Itanium ABI), `Fm27LiveSession` with fail-closed `MemoryTargetGuard`, `TransactionLedger` (async Batch Undo/Redo, Diff staging, `MassEditEngine`), `FreezeRegistry`, and isolated cross-platform vaults. |
| `ShinryoOrigin.Analytics` | `RoleCatalog` (98 unique FM27 roles), `RoleEvaluator`, `TraitFitEngine` (3-axis attributes/foot + 11 presets + 7 mentalities + active tactics sync), `AttributeStudioEngine` (RCA estimator, role budget rebalancer, surgical Clone DNA), `FormationCatalog` (12 formations + `.fmf` probe), `TacticsEngine`, `LeagueDataHubEngine`, `TacticsDossierExporter`, and `ScoutingWorkbenchEngine`. |
| `ShinryoOrigin.Desktop` | Cross-platform Avalonia 11.3 UI (`OriginTheme`, custom Skia/Drawing visuals `HexRadarChart`, `LeagueScatterChart`, `TacticalPitchControl`, `PositionMapControl`, `FlagBadgeControl`, `MetricBar`, `DuelBar`, `PlayerPortraitControl`, `ClubCrestControl` with local facepack/logopack auto-resolver), multi-tab Player Studio, Diff Inspector, Live Tools & Guided USB Mobile Hub, bilingual 11-screen `OnboardingDialog`, and VI/EN localization. |
| `ShinryoOrigin.Tests` | 101 xUnit unit, synthetic PE32+/ELF64/Mach-O/GDB-RSP RAM safety, analytics, and headless Avalonia UI layout/visual verification tests. |

---

## Keyboard Shortcuts

| Shortcut (Win / macOS) | Action |
| :--- | :--- |
| `Ctrl+K` / `⌘K` | Open unified **Players & Clubs Command Palette** |
| `Ctrl+S` / `⌘S` | **Commit staged edits** to live FM27 memory (or sandbox ledger) |
| `Ctrl+Z` / `⌘Z` & `Ctrl+Y` / `⌘⇧Z` | Atomic **Undo / Redo** |
| `Ctrl+D` / `⌘D` | **Pin / Compare** active player in Global A/B Compare Tray |
| `Ctrl+1–7` / `⌘1–7` | Switch modules (`Players`, `Clubs`, `Squad Builder`, `Tactics & Data Hub`, `Scouting`, `Live Tools`, `Regen Studio`) |
| `F5` / `⌘R` | **Reload live FM27 / FM Touch** world while preserving current section & open player tabs |
| `F1` | Open Help, Shortcuts, Flag Language Picker & 11-Screen Interactive Guide |

---

## For Developers: Build from Source

*(Regular FM27 players do NOT need this section — use the **[Quick Download](#%EF%B8%8F-quick-download-no-coding--no-net-required)** links above.)*

### Prerequisites
- Windows 10 / 11 (x64) **or** macOS 12+ (Apple Silicon `arm64` / Intel `x64`)
- [.NET 10 SDK](https://dotnet.microsoft.com/) *(only required when building from source; packaged releases are self-contained)*

### Build & Run Tests
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
```

### Package Standalone Portable Releases
- **Windows x64:**
  ```powershell
  .\scripts\build-release.ps1 -Version 3.11.1
  ```
  Produces standalone `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe` and `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip`.
- **macOS (`osx-arm64` Apple Silicon & `osx-x64` Intel `.app` Bundles):**
  - Cross-build from Windows:
    ```powershell
    .\scripts\build-macos.ps1 -Version 3.11.1
    ```
  - Native build on MacBook:
    ```bash
    chmod +x scripts/build-macos.sh
    ./scripts/build-macos.sh 3.11.1
    ```
  - Produces `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip` and `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip`.
  - On macOS first launch (for unsigned/ad-hoc `.app` bundles), run once if Gatekeeper warns: `xattr -cr /Applications/ShinryoFM27-Origin.app`
  - **macOS Live Memory Note:** Live RAM reading/writing on macOS uses `Mach VM` (`task_for_pid` / `mach_vm_read_overwrite`). Desktop Steam builds may require debugger/task permission; sandboxed Apple Arcade builds block external `task_for_pid` by macOS design (Sandbox Demo mode always works out of the box).

### Live Usage Safety Note
- Supports **Sandbox Demo** mode immediately with zero setup.
- For **live FM27 RAM editing**, launch Football Manager 27 and load a save, then open **ShinryoFM27-Origin**. Pending edits stay safely staged until you press `Ctrl+S` / **Save Edits**, and can be inspected or discarded individually in the **Diff Inspector** or atomically via **Undo (`Ctrl+Z`)**.

---

## License

Released under the [MIT License](LICENSE).

---

## Support / Buy Me a Coffee

If **ShinryoFM27-Origin** saves you hours of scouting, tactic testing, or live save editing, consider buying me a coffee!

<div align="center">

<a href="https://paypal.me/TrieuNguyen2695">
  <img src="docs/assets/paypal-buy-me-a-coffee.png" alt="PayPal Buy me a coffee (@TrieuNguyen2695)" width="240" />
</a>

**[PayPal · @TrieuNguyen2695](https://paypal.me/TrieuNguyen2695)**  
_Thank you for your support!_

</div>
