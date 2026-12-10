<div align="center">

# ShinryoFM27-Origin `v3.11.2`

**Live Memory Editor (PC/Mac & FM Touch USB), Tactical Analyzer, Scouting Hub & Bilingual Suite (EN / VI) for Football Manager 27 on Windows and macOS**

[![Download Latest Release](https://img.shields.io/badge/DOWNLOAD_LATEST-v3.11.2_(.exe_%2F_.app)-22C55E?style=for-the-badge)](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/latest)

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20macOS%20arm64%2Fx64-0EA5E9.svg)](#quick-download-no-coding--no-net-required)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#for-developers-build-from-source)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#step-by-step-screen-guide)
[![Tests](https://img.shields.io/badge/Tests-102%20Passing-22C55E.svg)](#for-developers-build-from-source)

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
| **Windows 10 / 11 (64-bit PC / Laptop)** | **[`ShinryoFM27-Origin-v3.11.2-Windows-64bit.exe`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.2/ShinryoFM27-Origin-v3.11.2-Windows-64bit.exe)** *(Recommended — Single `.exe`)*<br>or **[`ShinryoFM27-Origin-v3.11.2-Windows-Portable.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.2/ShinryoFM27-Origin-v3.11.2-Windows-Portable.zip)** *(ZIP archive)* | Double-click `.exe` to run immediately (no `.NET` install needed). If Windows SmartScreen appears, click **More info → Run anyway**. |
| **MacBook Apple Silicon (M1 / M2 / M3 / M4, 2020+)** | **[`ShinryoFM27-Origin-v3.11.2-MacBook-AppleSilicon-M1-M2-M3-M4.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.2/ShinryoFM27-Origin-v3.11.2-MacBook-AppleSilicon-M1-M2-M3-M4.zip)** | Unzip → drag **`ShinryoFM27-Origin.app`** to **Applications**.<br>First-time unlock (unsigned app): run `xattr -cr /Applications/ShinryoFM27-Origin.app` in Terminal once. |
| **MacBook Intel (2019 & older)** | **[`ShinryoFM27-Origin-v3.11.2-MacBook-Intel-OldMac.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.2/ShinryoFM27-Origin-v3.11.2-MacBook-Intel-OldMac.zip)** | Same steps: unzip → drag to **Applications** → run `xattr -cr /Applications/ShinryoFM27-Origin.app` once if macOS warns. |

> **Not sure which MacBook file to pick?** Click the **Apple logo (``)** top-left → **About This Mac**: if **Chip** says `Apple M1 / M2 / M3 / M4` pick **AppleSilicon**; if **Processor** says `Intel` pick **Intel-OldMac**.

---

## Why ShinryoFM27-Origin?

Traditional FM tools split scouting, editing, and tactic testing across separate windows—and let you tweak attributes without showing CA impact or protecting against stale memory writes.

**ShinryoFM27-Origin v3.11.2** brings **live editing (PC/Mac Desktop and FM Touch over USB)**, a **98-role Squad Builder**, **Deep Tactics & Data Hub**, **multi-filter Scouting**, and a **Wonderkid Studio** into a single portable executable for **Windows (`.exe`) and macOS (`.app`)**—100% free under MIT with a built-in **20-club Sandbox Demo**.

---

## Key Highlights

| Feature | Conventional FM Tools | **ShinryoFM27-Origin v3.11.2** |
| :--- | :--- | :--- |
| **Desktop ↔ FM Touch USB** | PC/Mac only | Switch between **FM27 Desktop** and **FM Touch · USB Live** anytime. Connects via USB to **Android** & **iOS / iPadOS** with a built-in USB Hub and ready-to-copy setup commands *(see [Section 13](#13-how-to-use-fm-touch-usb-android--ios))* |
| **Attributes & CA Control** | Blind numeric edits with no CA visibility | Live **Recommended CA (RCA)** gauge, **Role Budget Rebalancer** (shifts surplus points to core role attributes without inflating CA), **Clone DNA**, and **Right-Click Field Revert** |
| **Positions & Feet** | Manual 1–20 typing for 14 positions | **1-Click `20 ↔ 1` toggles** on any position code (`ST`, `AMC`, `DR`…), **2D Pitch Map**, and **Left/Right Foot (1–20)** sliders with quick presets |
| **63 Traits by Active Tactics** | Static checklist unlinked to tactics | Syncs with your active formation & role, flags missing attribute prerequisites, and ranks traits for 1-click **`+ Add Top 4 Fitting`** |
| **"Test in XI" & 1v1 Compare** | Edit transfers manually just to test fit | Drop any player into your formation without touching your save to preview line deltas, plus global **`Pin A/B` (`Ctrl+D`)** 1v1 comparison |
| **Safe Editing & Undo** | Direct overwrite on every click | Changes only write when you press **`Ctrl+S`**; inspect or discard items individually, guarded by entity ID checks and batch **`Ctrl+Z` / `Ctrl+Y`** Undo/Redo |
| **Top 18 Match Prep & Freeze** | Heal players one by one; freezes break after save reload | **Matchday Top 18** heals 18 squad players in 1 click; press **`F5`** after advancing days to resync & keep active freezes working |
| **Auto Memory Discovery** | Relies on static offset tables that break every patch | Scans game memory structure dynamically on attach with zero bundled third-party offset tables |
| **Tactics, Data Hub & Regen** | Separate tools or bare charts | **98 FM27 roles**, 12 formations + `.fmf` loader, **4 Phases / 23 Instructions**, `.md` reports, **3 Team Radars**, **League Scatter**, deep Scouting, Club Editor & Wonderkid Studio |
| **Bilingual (EN / VI)** | English-only | First-launch flag picker + anytime **`Tiếng Việt` / `English`** switcher and built-in **11-Screen Interactive Guide** |
| **Free & Portable (MIT)** | Paid tiers, ads, or installers required | 100% free & MIT open source; standalone `.exe` and `.app` with zero `.NET` installation required |

---

## Step-by-Step Screen Guide

*(Screenshots show the English UI. Pick **English** or **Tiếng Việt** on launch or switch anytime from the bottom-right footer.)*

### 0. Language Selection & Desktop / FM Touch Mode Switch
![First-Launch Language Picker](docs/screenshots/00-language-picker.png)

1. On first launch, choose **Vietnam (`Tiếng Việt`)** or **United States (`English`)** from the two-flag picker.
2. On every launch, pick **Football Manager 27 · Desktop** or **FM Touch · USB Live** directly on the start screen alongside the inline **`Tiếng Việt` | `English`** flag buttons.
3. Switch languages anytime via the footer **`Tiếng Việt` / `English`** pill (right-click it or press **`F1`** to reopen the full two-flag picker).

---

### 1. Players Browser, Smart Search & Batch Mass Edit
![Players Browser](docs/screenshots/01-players-browser.png)

1. Type search queries (e.g. `st u21 ca>140 milan`) or click filter chips (**U21 Wonderkids**, **CA ≥ 165**, **PA ≥ 175**).
2. **Single-click** any player to preview their **6-axis Radar** and **Top 3 Roles** on the right.
3. **Double-click** (or click **Open Profile**) to edit; hold `Ctrl` / `Shift` across rows for batch actions (**Heal 100%**, **Match CA = PA**, **+2 Attributes**).

---

### 2. Attributes, Recommended CA & Clone DNA
![Player Studio Editor](docs/screenshots/02-player-studio-editor.png)

1. Watch **Rec CA** update as you edit attributes; click **Sync CA → Rec** to align CA with true strength.
2. Click **Focus Role Budget** to shift surplus points from minor stats into core role attributes without inflating CA.
3. Edited stats show **`+N` / `-N`** deltas and a tab badge (`•1`). **Right-click any row** → **Revert Field** to undo one stat, or click **Clone DNA…** to copy a mentor template.

---

### 3. 14-Position Pitch Map & Preferred Feet (1–20)
![Positions and Feet](docs/screenshots/03-positions-and-feet.png)

1. **Click any Position Code (`ST`, `AMC`, `DR`, `MC`…)** to toggle **`20 ↔ 1`** (`Natural ↔ Unfamiliar`) instantly.
2. You can also click nodes on the **2D Pitch Map**, type `1–20`, or apply presets (**Front 3**, **Midfield Trio**, **Back Line**, **All 14 = 20**).
3. Under **PREFERRED FEET (1–20)**, tune Left/Right ratings or use quick presets (**20/20**, **Left 20/12**, **Right 12/20**, **Swap L ↔ R**)—all undoable with `Ctrl+Z`.

---

### 4. 63 Player Traits & Tactics Sync
![3-Axis Trait Advisor](docs/screenshots/04-traits-3axis-advisor.png)

1. **`⚡ Synced Tactics`** automatically reads the player's slot, Role, Preset, and Mentality from your active formation.
2. Each trait displays a **FitScore (0–99)** and warns if key prerequisite stats or weak foot ratings are too low.
3. Click **`+ Add Top 4 Fitting`** to equip top matching traits, **Remove Conflicts** to clear clashes, or click **`↺ Sync Active Tactics`** after testing custom filters.

---

### 5. Squad Builder (98 Roles) & "Test in XI"
![Squad Builder Sim](docs/screenshots/05-squad-builder-sim.png)

1. Click any starter on the **2D Pitch** to browse ranked replacements and assign any of **98 FM27 roles**.
2. Switch to **Squad Depth Matrix** (top-right) to check Starter + Backup coverage across all 11 positions, or load **`.fmf`** tactic files.
3. Click **Test in XI** on any player to preview line and overall `+Δ` impact in the **WHAT-IF XI SIM** banner without modifying your save.

---

### 6. Tactics Rating & Deep Analysis (4 Phases & 23 Instructions)
![Tactics Deep Analysis](docs/screenshots/06-tactics-deep-analysis.png)

1. Pick your Club, Formation, Preset, Mentality, and any **Opponent** to compare lines in **Head to Head**.
2. Review **Improvements** & **Full XI & Bench**—thin positions link straight to Scouting via **`+ Find backup →`**.
3. Open **FM27 Deep Analysis** for **4 Phases** and **23 Tactical Instructions**, then click **Export Dossier (`.md`)** to save a full report.

---

### 7. Data Hub — Team Radars & League Scatter
![Data Hub League Visuals](docs/screenshots/07-datahub-league-visuals.png)

1. In **Tactics & Data Hub**, open **FM27 Deep Analysis & Data Hub → Data Hub · League Visuals**.
2. Compare **Team Overview**, **Team Attack**, and **Team Defence** hexagonal radars against the League Average.
3. Check the **Attack-vs-Defence Scatter Plot** below or switch to **Data Hub · Player Analysis** to benchmark individual players.

---

### 8. Scouting Hub & 1v1 Compare (`Pin A/B`, `Ctrl+D`)
![Scouting Workbench](docs/screenshots/08-scouting-workbench.png)

1. Filter using 1-click presets (**U21 Wonderkids**, **Expiring ≤ 6m**, **Pressing Monsters**, **Big Match Stars**) or expand **Advanced Filters** (Consistency, Big Matches, Injury Proneness, Traits, contracts).
2. Click any target to compare them head-to-head against your current starter on the right.
3. Explore **Squad Planner**, **Analytics & Scatter**, and **Shortlists**, or click **Pin A/B** (`Ctrl+D`) anywhere for a 1v1 duel modal.

---

### 9. Clubs, Finances, Facilities & Staff
![Clubs and World](docs/screenshots/09-clubs-and-world.png)

1. Select any club on the left (or press `Ctrl+K`) to inspect finances, wage bill, and expiring contracts.
2. Edit Balance, Transfer/Wage Budgets, Ticket Price, and **1–20 Facilities / Youth / Recruitment** ratings directly.
3. Run club-wide tools (**Heal Whole Squad**, **Max Morale Squad**, **Extend Expiring (+2y)**, **Match CA = PA (U21)**)—all synced with open player tabs.

---

### 10. Regen / Newgen & Make Wonderkid Studio
![Regen Wonderkid Studio](docs/screenshots/10-regen-wonderkid-studio.png)

1. Track global **U18 / U21** intakes or run a **Golden Generation** scan for any club.
2. Open **Make Wonderkid…** (or click it in any Player Profile header) to apply potential and DNA templates cleanly.
3. Click **`N unsaved patch(es) ▴`** bottom-left to review staged edits in **Live Diff Inspector** before saving with **`Ctrl+S`**.

---

### 11. Light / Dark Theme & Instant `EN / VI` Switcher
![Light Theme](docs/screenshots/11-light-theme.png)

1. Click **Dark / Light** in the bottom-right footer to switch themes anytime.
2. Click the **`English` / `Tiếng Việt`** flag pill right beside it to switch the full app language immediately.
3. Click **Faces/Logos…** to link your local FM graphics folder across pitches, lists, and Scout Reports.

---

### 12. Built-In 11-Screen Interactive Guide
![Onboarding Screen Guide](docs/screenshots/12-onboarding-screen-guide.png)

1. Click **Guide** in the bottom-right footer (or press **`F1`**) anytime.
2. Toggle **`🌐 English → VI`** in the Guide header to switch walkthroughs on the fly.
3. Click any of the **11 Screen Pills** (including **`11. FM Touch (USB)`**), read the numbered steps and pro tips, and click **Open Screen →** to jump there directly.

---

### 13. How to Use FM Touch USB (Android & iOS)

*(FM Touch USB mode edits **live RAM while the game is running**, not `.fm` / `.fmt` files on disk.)*

1. **Prepare on Phone / iPad:** Open **FM Touch**, load into your save game (not the Main Menu), and plug in your USB cable:
   - **Android:** Enable **USB Debugging** and tap **Allow**. Root (`su`) connects directly; non-root devices use `adb forward` + `gdbserver` (ready-to-copy commands are shown in **Live Tools → USB Mobile Hub**).
   - **iOS / iPadOS:** Tap **Trust This Computer** (on Windows, install **Apple Devices / iTunes** so `usbmuxd` runs), then start `pymobiledevice3` / `iproxy` using the command in the app.
2. **Open Tool & Connect:** Open **ShinryoFM27-Origin**, switch to **FM Touch · USB Live**, and click **Connect USB** (or open **USB Mobile Hub** to check readiness).
3. **Edit & Apply:** Edit players, attributes, clubs, or tactics on PC/Mac. Review or Undo (`Ctrl+Z` / `⌘Z`) anytime, then click **Save to FM Touch** (`Ctrl+S` / `⌘S`).
4. **Save Game in FM Touch:** **Do not reload the game**—edits apply live while the game is running. After clicking Save in the tool, switch screens in FM Touch to see the updated stats and save your game. When advancing days, press **`F5`** (`⌘R`) in the tool before editing again.

---

## Architecture

| Project | Responsibilities |
| :--- | :--- |
| `ShinryoOrigin.Core` | Domain entities (`PlayerEntity`, 54 `Attr`, 63 `TraitFlag`, 14 `PositionSlot`, 8 `PersonalityTrait`, `ContractClause`, `ClubEntity`, `StaffEntity`, `StadiumEntity`, `NationEntity`, `CompetitionEntity`), `Win32MemoryChannel` + `MacOsMemoryChannel` (Mach VM) + `AdbRootMemoryChannel` + `GdbRspMemoryChannel` + `UsbmuxdClient`, clean-room `Fm27RuntimeScanner` (PE32+ MSVC x64, Android ELF64 `extractNativeLibs="false"` APK probing, iOS Mach-O 64-bit Itanium ABI), `Fm27LiveSession` with fail-closed `MemoryTargetGuard`, `TransactionLedger` (async Batch Undo/Redo, Diff staging, `MassEditEngine`), `FreezeRegistry`, and isolated cross-platform vaults. |
| `ShinryoOrigin.Analytics` | `RoleCatalog` (98 unique FM27 roles), `RoleEvaluator`, `TraitFitEngine` (3-axis attributes/foot + 11 presets + 7 mentalities + active tactics sync), `AttributeStudioEngine` (RCA estimator, role budget rebalancer, surgical Clone DNA), `FormationCatalog` (12 formations + `.fmf` probe), `TacticsEngine`, `LeagueDataHubEngine`, `TacticsDossierExporter`, and `ScoutingWorkbenchEngine`. |
| `ShinryoOrigin.Desktop` | Cross-platform Avalonia 11.3 UI (`OriginTheme`, custom Skia/Drawing visuals `HexRadarChart`, `LeagueScatterChart`, `TacticalPitchControl`, `PositionMapControl`, `FlagBadgeControl`, `MetricBar`, `DuelBar`, `PlayerPortraitControl`, `ClubCrestControl` with local facepack/logopack auto-resolver), multi-tab Player Studio, Diff Inspector, Live Tools & Guided USB Mobile Hub, bilingual 11-screen `OnboardingDialog`, and VI/EN localization. |
| `ShinryoOrigin.Tests` | 102 xUnit unit, synthetic PE32+/ELF64/Mach-O/GDB-RSP RAM safety, analytics, and headless Avalonia UI layout/visual verification tests. |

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
  .\scripts\build-release.ps1 -Version 3.11.2
  ```
  Produces standalone `dist\release-v3.11.2\ShinryoFM27-Origin-v3.11.2-Windows-64bit.exe` and `dist\release-v3.11.2\ShinryoFM27-Origin-v3.11.2-Windows-Portable.zip`.
- **macOS (`osx-arm64` Apple Silicon & `osx-x64` Intel `.app` Bundles):**
  - Cross-build from Windows:
    ```powershell
    .\scripts\build-macos.ps1 -Version 3.11.2
    ```
  - Native build on MacBook:
    ```bash
    chmod +x scripts/build-macos.sh
    ./scripts/build-macos.sh 3.11.2
    ```
  - Produces `dist\release-v3.11.2\ShinryoFM27-Origin-v3.11.2-MacBook-AppleSilicon-M1-M2-M3-M4.zip` and `dist\release-v3.11.2\ShinryoFM27-Origin-v3.11.2-MacBook-Intel-OldMac.zip`.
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
