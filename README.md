# Beam — Projector Mode for Windows

> Plug in. Look right. Every time.

[![CI](https://github.com/patbaumgartner/beam-windows/actions/workflows/ci.yml/badge.svg)](https://github.com/patbaumgartner/beam-windows/actions/workflows/ci.yml)
[![Release](https://github.com/patbaumgartner/beam-windows/actions/workflows/release.yml/badge.svg)](https://github.com/patbaumgartner/beam-windows/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11-blueviolet)](global.json)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg)](CONTRIBUTING.md)

Beam is a small, per-user Windows tray app that gives you a **presentation state** the
moment you plug in a projector: it removes the black bars, applies a readable DPI, and
temporarily turns **Night Light** off — then restores every setting **exactly** when the
projector disconnects.

```mermaid
%%{init: {"flowchart": {"wrappingWidth": 320}}}%%
flowchart LR
    A["Plug in projector<br/><br/>- duplicate mode<br/>- 16:9 shared source<br/>  (no more black bars)<br/>- readable DPI<br/>- Night Light OFF"]
    --> B["Disconnect<br/><br/>- restore original<br/>  topology + resolution<br/>- restore DPI<br/>- restore Night Light<br/>  (semantic, verified)"]
```

<p>
  <img src="docs/media/before-after.svg" alt="Before: mirrored 16:10 desktop letterboxed on a 16:9 projector; after: shared 16:9 source with readable DPI" width="720">
</p>

## Why

Windows' "Duplicate" mode mirrors your laptop's *own* aspect ratio. If your panel is
16:10 and the projector is 16:9, you get black bars and tiny text every single time you
present. No built-in feature fixes this, and no mainstream Windows utility does the whole
job — detect → fix → roll back. That gap is why Beam exists (full rationale in
[docs/README.md](docs/README.md)).

## Features

- 🖥️ **Automatic trigger** — watches displays, and the moment an external display is
  mirrored with an aspect mismatch, Beam goes to work.
- 🔌 **Present on connect** — opt in per display under *Settings → Devices*, and Beam starts
  presenting as soon as that projector is plugged in, even if Windows extended the desktop.
- 📐 **Matches the projector's shape** — picks the best mode the shared source supports in
  the projector's own aspect ratio (16:9 for most, 16:10 for WUXGA, 4:3 for older ones), 60 Hz
  preferred, with the projector's **native resolution ranked first** (switchable in Settings).
- 🖥️➡️🖥️ **Mirror or Extend — your choice** — the *Projector screen* setting (persisted in
  `settings.json`, default **Mirror**) decides what Beam does when it applies presentation
  mode: mirror the laptop onto the projector with a shared 16:9 source, or **extend** onto
  the projector and put the best 16:9 mode on the external display. Extend is the right
  choice for projectors that cannot mirror cleanly (e.g. video-wall processors).
- 🔍 **Readable DPI** — scales the shared source to a sane value via the same undocumented
  API the Settings app uses.
- 🌙 **Night Light awareness** — temporarily disables the *real* Windows Night Light
  (CloudStore state, verified by re-read) and restores it semantically on disconnect.
- ↩️ **Exact rollback** — restores topology, sourced resolutions, Night Light, DPI, and the
  extras when the display goes away. Safe even if Beam is killed mid-fix.
- 😴 **Presentation extras** — while presenting: keep the display awake, silence
  notification toasts (Do Not Disturb), switch audio to the projector's HDMI output. Each
  is switchable in Settings, and a failing extra never breaks the fix.
- 🎛️ **Settings window** — enable/hotkey, pause preset (15 min / 1 h / indefinite),
  projector-mode policy (projector screen Mirror/Extend, prefer native resolution, fixed DPI
  target, Night Light, restore on disconnect), extras, a known-devices table (auto-apply /
  present on connect / forget), and advanced options (export settings, open log folder, safe-mode
  indicator + reset). The **hotkey defaults to Win+Alt+P**; `Win+P` is rejected in any
  spelling because it belongs to Windows' own projector flyout and is never registered by
  Beam.
- 🧯 **Diagnostics window** — live 200-event timeline, a copyable summary, and a sanitized
  export bundle (no machine/user names) to attach to a bug report, plus re-evaluate-now and
  safe-mode reset.
- 🖱️ **Responsive tray menu** — status header, then *Apply projector mode now* (with the
  global-hotkey hint; with **no monitor connected it simulates presentation mode** instead of
  failing — Night Light off, DPI applied, extras on, stays Active until Undo) and *Undo projector
  mode*. Below that: Pause/Resume plus **Pause for 15 min / 1 h**, **Night Light**, **Ignore this
  display**, **Launch at sign-in**, **Settings…**, **Diagnostics…** and *Open log folder*.
- 🌗 **Light and dark** — the menu and both windows have the Windows 11 look and follow your theme.
- 🔔 **Tells you about new versions** — once a day Beam asks GitHub for the latest release and adds
  a line to the menu when there is one. It never downloads or installs anything by itself. This is
  its only network access; switch it off under *Settings → General* and Beam stays offline.
- 💠 **High-beam icon** — the tray icon and the `Beam.exe` icon are the scalable SVG in
  Pantone 638C over a deep halo, rasterised by `installer/generate-icon.ps1`; rendered
  crisp at any size and readable on light and dark taskbars (see
  [assets/ATTRIBUTION.md](assets/ATTRIBUTION.md)).
- 🧰 **CLI** — `beam status`, `beam devices`, `beam apply`, `beam restore`,
  `beam dpi`, `beam nightlight` with `--json` and documented exit codes — for scripts and
  power users.
- 🔒 **No admin** — per-user install and runtime; never elevates.
- 🧪 **Tested** — over 1000 xUnit tests, with the application layer driven entirely through
  fake ports. Core is at ~91% line coverage and App at ~94%; see
  [test-strategy.md](docs/05-delivery/test-strategy.md) and
  [docs/06-development/testing.md](docs/06-development/testing.md).

## Quick start

### Installer (recommended)

Download the latest installer from the
[Releases](https://github.com/patbaumgartner/beam-windows/releases) page and run it.
Beam is not code-signed (see [ADR-0016](docs/04-adr/ADR-0016-distribution.md)), so
Windows SmartScreen may show an "unknown publisher" warning — that's expected; each
release also ships `SHA256SUMS.txt` to verify the download.
Keep **Launch Beam at sign-in** ticked. That's it — Beam lives in the tray.
The installer and portable ZIP are **self-contained**: no .NET runtime or SDK installation is
required on the machine where Beam runs. Each package includes the MIT license, third-party
attribution, and a `SHA256SUMS.txt` file for integrity verification.

### Build from source

[.NET 11 SDK](https://dot.net) is required (version pinned in `global.json`).

```powershell
git clone https://github.com/patbaumgartner/beam-windows.git
cd beam-windows
dotnet build Beam.sln
dotnet test Beam.sln
pwsh eng/coverage.ps1        # per-assembly coverage table
```

The suite runs on any Windows machine with the SDK; no projector is required. See
[docs/06-development/testing.md](docs/06-development/testing.md) for the test layout and
[architecture.md](docs/06-development/architecture.md) for the dependency rules.

## Usage

<p>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/media/tray-menu-dark.png">
    <img src="docs/media/tray-menu.png" alt="Screenshot of the Beam tray menu while monitoring: status line, Apply projector mode now (Win+Alt+P), Undo projector mode, Pause Beam, Pause for 15 min, Pause for 1 h, Night Light (ticked), Ignore this display, Launch at sign-in, Settings, Diagnostics, Open log folder, Exit Beam" width="280">
  </picture>
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/media/settings-dark.png">
    <img src="docs/media/settings.png" alt="Screenshot of the Beam settings window: General, Projector mode and While presenting sections, each with its options ticked" width="480">
  </picture>
</p>

### Tray

| Menu item | What it does |
|---|---|
| **Status** | Rich session header (read-only) |
| **Update available** | Only there when a newer release exists; opens its download page |
| **Apply projector mode now** | Manually run the fix (shows the global-hotkey hint); enabled only while idle. With no external monitor connected it **simulates** presentation mode (Night Light off, DPI applied, extras on) and stays Active until Undo |
| **Undo projector mode** | One-click revert of an active fix (mode + DPI + Night Light + extras); enabled only while presenting |
| **Pause / Resume** | Stop / restart reacting to display changes |
| **Pause for 15 min / 1 h** | Timed pause with automatic resume |
| **Night Light** | Turn Windows Night Light on or off; the tick shows its real state |
| **Ignore this display** | Leave a connected display alone from now on |
| **Launch at sign-in** | Add/remove Beam from Windows startup (HKCU Run key) |
| **Settings…** | Opens the settings window (general, projector mode, extras, devices, advanced) |
| **Diagnostics…** | Live event timeline, copy summary, sanitized export bundle, re-evaluate now, reset safe mode |
| **Open log folder** | Opens `%LOCALAPPDATA%\Beam` with `beam.log` / `beam-detailed.jsonl` |
| **Exit Beam** | Quit |

### CLI

```text
beam status [--json]                 Current topology + the running tray's live `session` block (via status.json)
beam devices [--json]                Every display path, active and inactive
beam apply [--dry-run] [--json]      Run the fix (or print the plan only)
beam restore [--nightlight] [--json]  Roll back (optionally re-enable Night Light)
beam dpi read|set <percent> [--device <gdi>] [--json]
beam nightlight <on|off> [--json]
```

Exit codes: `0` success · `1` failure · `2` bad arguments · `3` no projector · `4` unsupported.
When the CLI component is installed, Beam adds its directory to the per-user `PATH`; open a new
terminal and use `beam` directly. For the portable ZIP, run `.\beam.cmd` (or `.\Beam.Cli.exe`)
from the extracted folder. Uninstall removes only Beam's own PATH entry.
(The tray/hotkey "Apply projector mode now" simulates presentation mode when no projector is
connected, but `beam apply` keeps its script-friendly contract and still exits `3` — scripts
can rely on it.)

While the tray is running it owns presentation mutations: direct `beam apply` / `beam restore`
are refused with a clear error; use the tray's Apply/Undo actions instead. Read-only commands,
`dpi`, and `nightlight` remain available. Standalone CLI apply/restore includes bounded
verification, rollback, and persisted recovery snapshots.

```powershell
beam status --json
beam apply --dry-run
beam restore
```

## How it works

1. **Detection** — `DisplayInventory` queries `QueryDisplayConfig`. Duplicate mode is
   detected from `currentTopologyId` (`DISPLAYCONFIG_TOPOLOGY_CLONE`), the canonical signal
   on Windows 11 (see [UC-07](docs/02-use-cases/UC-07-restore-on-disconnect.md)).
2. **Fix** — `DisplayModeController` enters the topology chosen by the *Projector screen*
   setting (clone/mirror by default, extend via `SDC_TOPOLOGY_EXTEND` when set to Extend),
   then scans `EnumDisplaySettingsEx` for the best mode in the projector's shape. `DpiController`
   reads and sets the source's DPI scale (`DisplayConfigGetDeviceInfo(-3/-4)`).
3. **Night Light** — `NightLightController` writes the user's CloudStore state blob for the
   real Settings toggle, and re-reads it to verify.
4. **Rollback** — on disconnect (or manual restore), `SetDisplayConfig` restores the
   extended topology and each captured DEVMODE; Night Light is restored semantically.

The engine is deliberately layered:

<p>
  <img src="docs/media/architecture.svg" alt="Beam layering: Tray, Cli, Windows adapters on top; Beam.App orchestration in the middle; Beam.Core domain at the bottom" width="640">
</p>

| Layer | Knows about | Never references |
|---|---|---|
| `Beam.Core` | domain types, ports, logging abstraction | Windows, UI, P/Invoke |
| `Beam.App` | orchestration, journal, file logging | `Beam.Windows`, `Beam.Tray`, WinForms |
| `Beam.Windows` | Win32/WinRT adapters implementing the ports | UI |
| `Beam.Tray` / `Beam.Cli` | composition roots | — |

The presentation sequence lives in `Beam.App` and talks only to Core ports, so the whole
apply → active → disconnect → restore cycle is unit-tested with fakes — no projector, no
screen blanking. The session state machine is exhaustively matrix-tested (every state ×
every transition):

<p>
  <img src="docs/media/session-state-machine.svg" alt="Session state machine: Idle → Applying → Active → Restoring → Idle, with Paused side-state" width="640">
</p>

That split also means the pure engine can be donated to PowerToys as-is
(see [ADR-0001](docs/04-adr/ADR-0001-upstream-path.md),
[ADR-0014](docs/04-adr/ADR-0014-application-layer-and-ports.md), and
[docs/05-delivery/upstream-plan.md](docs/05-delivery/upstream-plan.md)).

## Project layout

| Path | Purpose |
|---|---|
| [`src/Beam.Core`](src/Beam.Core) | Pure domain: topology model, trigger, DPI planning, Night Light codec, ports |
| [`src/Beam.App`](src/Beam.App) | UI-free application layer: session state machine, presentation sequence, journal, file logging |
| [`src/Beam.Windows`](src/Beam.Windows) | Thin Win32/WinRT adapters that implement the Core ports |
| [`src/Beam.Tray`](src/Beam.Tray) | Composition root: WinForms tray + WPF settings/diagnostics windows (`Beam.exe`) |
| [`src/Beam.Cli`](src/Beam.Cli) | Scriptable CLI composition root (`Beam.Cli.exe`, invoked as `beam`) |
| [`tests/`](tests) | Six xUnit projects: Core, App, Windows, Tray, CLI, Architecture |
| [`eng/`](eng) | Coverage reporter/gate and Markdown link checker used by CI |
| [`spikes/`](spikes) | Numbered proof-of-concept spikes (S1–S7) |
| [`docs/`](docs) | Vision, research, use cases, arc42, ADRs, delivery and development notes |

## Building the installer locally

Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php) (or `winget install
JRSoftware.InnoSetup`).

```powershell
.\installer\build.ps1                 # publish + compile to .\artifacts
.\installer\build.ps1 -Version 0.3.2  # tag a different version
```

CI builds a snapshot installer on every push to `main` and a release installer for every
`v*` tag — no local tooling needed.

## Quality gates

Every pull request runs the same gates locally and in CI:

| Gate | Command | Bar |
|---|---|---|
| Build | `dotnet build Beam.sln -c Release` | zero warnings (warnings are errors) |
| Formatting | `dotnet format Beam.sln --verify-no-changes` | clean |
| Tests | `dotnet test Beam.sln -c Release` | all pass, no hardware required |
| Architecture | `Beam.Architecture.Tests` | project-reference rules and no UI/P/Invoke in portable layers |
| Coverage | `pwsh eng/coverage.ps1 -NoTest -Enforce` | Core ≥ 85%, App ≥ 80%, CLI ≥ 75% |
| Mutation | `pwsh eng/mutation-test.ps1 -MaxMutants 50` | zero surviving mutants; broken/missing baselines fail closed |
| Docs | `pwsh eng/check-links.ps1` | every relative Markdown link resolves |

Windows and Tray coverage is reported for visibility but not gated: those assemblies are
thin OS adapters whose meaningful paths need a real graphics stack and are verified manually
against the hardware matrix in [test-strategy.md](docs/05-delivery/test-strategy.md).

## Roadmap & status

Phase 0–5 milestones are tracked in [docs/05-delivery/roadmap.md](docs/05-delivery/roadmap.md).
Current status: **0.3.2 shipped 2026-11-27** (production-safety patch on 0.3.1) — builds on 0.2.0 "Presenter Edition" with
Mirror/Extend projector-screen selection, simulated presentation mode for manual apply without
a projector, self-contained installer and portable distributions, a real `beam` command, and
broad reliability hardening. `Win+P` remains reserved for Windows (the default is `Win+Alt+P`).
Releases (installer + portable zip + SHA256SUMS) are published from GitHub Actions, unsigned by
decision (ADR-0016) — see [CHANGELOG.md](CHANGELOG.md) §0.3.2 (1017 tests, 0 failed).
Hardware verification runs are tracked in
[docs/05-delivery/hardware-matrix.md](docs/05-delivery/hardware-matrix.md). The long-term
goal remains donating the engine to [PowerToys PowerDisplay](docs/01-research/powertoys-landscape.md).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). This project follows the
[Contributor Covenant](CODE_OF_CONDUCT.md); security issues go through
[SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 Patrick Baumgartner — MIT was chosen for friction-free donation to
PowerToys (see [ADR-0012](docs/04-adr/ADR-0012-license.md)).
