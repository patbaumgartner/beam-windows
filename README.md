# Beam — Projector Mode for Windows

> Plug in. Look right. Every time.

[![CI](https://github.com/patbaumgartner/beam-windows/actions/workflows/ci.yml/badge.svg)](https://github.com/patbaumgartner/beam-windows/actions/workflows/ci.yml)
[![Release](https://github.com/patbaumgartner/beam-windows/actions/workflows/release.yml/badge.svg)](https://github.com/patbaumgartner/beam-windows/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11-blueviolet)](global.json)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg)](CONTRIBUTING.md)

Beam is a small Windows 11 tray app for people who present. Mirror your laptop to a projector and
Beam removes the black bars, makes the text readable and turns Night Light off. Unplug, and your
laptop goes back to exactly how it was.

<p>
  <img src="docs/media/before-after.svg" alt="Without Beam: black bars, tiny text and an orange tint on the projector. With Beam: the picture fills the screen, is easy to read and has true colours" width="720">
</p>

Windows has no setting for this. *Duplicate* keeps your laptop's own shape, so a 16:10 laptop on a
16:9 projector gets black bars and tiny text every time.

## Install

1. Download `BeamSetup-<version>.exe` from the
   [latest release](https://github.com/patbaumgartner/beam-windows/releases/latest) and run it.
2. Keep **Launch Beam at sign-in** ticked.

That's all: Beam waits in the tray, and its defaults suit most people. It needs Windows 11, but no
admin rights and no .NET installation.

Windows SmartScreen may warn about an "unknown publisher", because Beam is
[not code-signed](docs/04-adr/ADR-0016-distribution.md). Choose *More info → Run anyway*. To check
the download first, compare it with `SHA256SUMS.txt` on the release page:

```powershell
Get-FileHash .\BeamSetup-*.exe -Algorithm SHA256
```

Prefer not to install? `beam-<version>-portable.zip` holds the same app. Extract it and start
`Beam.exe`.

## Using Beam

Plug in the projector and choose *Duplicate* (`Win+P`). Beam does the rest, usually within a few
seconds. To start or undo it yourself, press **Win+Alt+P** or right-click the tray icon.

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

| Menu item | What it does |
|---|---|
| **Update available** | Appears when a newer release exists and opens its download page |
| **Apply projector mode now** | Starts projector mode by hand. With no projector connected it still applies the text size, Night Light and extras, until you undo |
| **Undo projector mode** | Puts everything back |
| **Pause Beam**, **Pause for 15 min / 1 h** | Stops reacting to displays, until you resume or for a set time |
| **Night Light** | Turns Windows Night Light on or off |
| **Ignore this display** | Leaves a connected display alone from now on |
| **Launch at sign-in** | Starts Beam with Windows |
| **Settings…**, **Diagnostics…**, **Open log folder** | Options, recent events, and the files for a bug report |

### Good to know

- **Projector shows up as a second screen?** Tick **Present on connect** for it under
  *Settings → Devices*. Beam then starts as soon as it is plugged in, even if Windows extends the
  desktop.
- **Projector cannot mirror cleanly?** Set *Projector screen* to **Extend** in Settings.
- **A desk monitor triggers Beam?** Choose *Ignore this display* in the menu.
- **Nothing happens?** Beam only steps in when the shapes differ. *Diagnostics…* shows what it saw.

## What it changes

| While presenting | Afterwards |
|---|---|
| Resolution in the projector's own shape (16:9, 16:10 or 4:3), native first | Original resolution and layout |
| Readable text size (DPI scale) | Original scale |
| Night Light off | Night Light as it was |
| Display stays awake, notifications silenced, sound through HDMI | As before |

Each of these can be switched off in Settings. If Beam or the laptop crashes while presenting, Beam
restores your display the next time it starts.

## Privacy

Beam has no telemetry and never asks for admin rights. Its only network request asks GitHub once a
day for the latest release number. Switch off *Tell me when a new version is available* in Settings
and Beam stays offline. Nothing is ever downloaded or installed by itself. Exported diagnostics
leave out your computer and user name. Details: [SECURITY.md](SECURITY.md).

## Command line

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
  <img src="docs/media/architecture.svg" alt="Beam.Tray and Beam.Cli use Beam.App and Beam.Windows, which never reference each other and both build on Beam.Core" width="640">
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
  <img src="docs/media/session-state-machine.svg" alt="Session states: Idle, Detecting, Applying, Active, Restoring and back to Idle; a failed step goes to Restoring, and Idle or Active can be paused" width="640">
</p>

That split also means the pure engine can be donated to PowerToys as-is
(see [ADR-0001](docs/04-adr/ADR-0001-upstream-path.md),
[ADR-0014](docs/04-adr/ADR-0014-application-layer-and-ports.md), and
[docs/05-delivery/upstream-plan.md](docs/05-delivery/upstream-plan.md)).

## Development

You need the [.NET 11 SDK](https://dot.net) (version pinned in `global.json`) and Windows. No
projector is required to run the tests.

```powershell
git clone https://github.com/patbaumgartner/beam-windows.git
cd beam-windows
dotnet build Beam.sln
dotnet test Beam.sln
.\installer\build.ps1   # optional: builds the installer, needs Inno Setup 6
```

### Project layout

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

### Quality gates

Every pull request must pass these in CI, and you can run them locally:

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

See [testing.md](docs/06-development/testing.md), [architecture.md](docs/06-development/architecture.md)
and [releasing.md](docs/06-development/releasing.md) for more. What changed in each version is in the
[changelog](CHANGELOG.md), plans are in the [roadmap](docs/05-delivery/roadmap.md), and real-display
test results are in the [hardware matrix](docs/05-delivery/hardware-matrix.md).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). This project follows the
[Contributor Covenant](CODE_OF_CONDUCT.md); security issues go through
[SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE) © 2026 Patrick Baumgartner — MIT was chosen for friction-free donation to
PowerToys (see [ADR-0012](docs/04-adr/ADR-0012-license.md)).
