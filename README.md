<div align="center">

# Codex Pulse

**See how much Codex capacity you have left, when it resets, and how your week is going.**

[![Windows](https://github.com/smafnan/codex-usage-widget/actions/workflows/windows.yml/badge.svg)](https://github.com/smafnan/codex-usage-widget/actions/workflows/windows.yml)
[![macOS](https://github.com/smafnan/codex-usage-widget/actions/workflows/mac.yml/badge.svg)](https://github.com/smafnan/codex-usage-widget/actions/workflows/mac.yml)
[![License](https://img.shields.io/badge/license-MIT-71f2cb)](LICENSE)

<img src="docs/preview.png" width="344" alt="Codex Pulse showing 68% remaining for five hours and 43% for the week">

<img src="docs/compact.png" width="344" alt="Compact view showing both remaining percentages">

_Windows previews with sample data_

[Download](https://github.com/smafnan/codex-usage-widget/releases/latest) · [Privacy](#privacy) · [Build](#build-from-source) · [Report a bug](https://github.com/smafnan/codex-usage-widget/issues/new)

</div>

## Install

You need a local Codex client that records usage limits in session logs. Run a turn in Codex, then open Pulse. No separate login or API key is required.

| Platform | Download | Installation |
| --- | --- | --- |
| Windows 10/11 x64 | [Setup.exe](https://github.com/smafnan/codex-usage-widget/releases/latest/download/CodexPulse-Windows-x64-Setup.exe) | Run Setup, then open Codex Pulse from Start. Installs for your user and includes .NET. |
| macOS 13+ · Apple Silicon and Intel | [Universal DMG](https://github.com/smafnan/codex-usage-widget/releases/latest/download/CodexPulse-macOS-Universal.dmg) | Open the image, drag Codex Pulse into Applications and launch it. Look for the terminal icon in the menu bar. |

**Publisher verification** — Windows Setup is unsigned. The Mac app has an ad-hoc signature and has not been notarized by Apple. Your OS may warn or block launch. Keep system protections enabled. If you cannot verify a download or your organization requires signing, build from reviewed source or contact your administrator.

Compare the download's SHA-256 with [SHA256SUMS.txt](https://github.com/smafnan/codex-usage-widget/releases/latest/download/SHA256SUMS.txt) from the same release before installing. A matching hash checks file integrity. It does not establish publisher identity.

```powershell
Get-FileHash .\CodexPulse-Windows-x64-Setup.exe -Algorithm SHA256
```

```sh
shasum -a 256 CodexPulse-macOS-Universal.dmg
```

To update, quit Pulse and install the newer release. To remove it, quit from the tray or menu bar, then use Windows Installed apps or move the Mac app to Trash. Preferences can remain after uninstall.

## Reading the widget

- **Remaining** shows the percentage available in each reported window. The bars turn amber at 25% and red at 10%. A dash means the last known reset has passed.
- **Weekly pace** compares the share used with the share of the week elapsed. If 60% of the week has passed and you used 45%, you are 15 percentage points under pace. This assumes evenly distributed use.
- **Snapshot age** tells you when Codex last reported limits. Pulse checks for changed files every second on Windows and every ten seconds on macOS while visible. Refresh rereads local data. It cannot request fresh limits from the service.

Drag the header to move, pin to keep the widget on top, and use the chevron to collapse it. The ellipsis menu switches between countdowns and local reset times. Restore a hidden widget from the Windows tray or Mac menu bar. On Windows, double-click the header or press **C** to collapse, **F5** to refresh and **Esc** to hide.

### Keep Pulse in place on Windows (1.1+)

Drag the header to the desired monitor. Click the pin until it is mint green to stay above regular windows. Choose **… → Lock position** to prevent dragging. Choose **Unlock position** to move again.

Pulse automatically pins its window across Windows virtual desktops. Toggle **… → Show on all desktops** to keep it on just one desktop. The header pin independently controls always-on-top. Automatic pinning uses an undocumented Windows Shell interface that may change between Windows versions. If unavailable, press **Win + Tab**, right-click the Codex Pulse preview and enable **Show this window on all desktops**.

The Windows widget checks for changes every second, while visible, using file notifications and a 30-second fallback scan. The age refers to the last recorded usage event. Unchanged data stays visible until its reported reset.

## Privacy

Pulse reads session files on your computer. It makes no network requests, sends no telemetry, and never needs your Codex authentication file. Session files can include prompts and code. Pulse reads portions into memory to extract usage events and does not save session text. It stores display preferences locally in Windows Local App Data or macOS user defaults.

The reader looks under `$CODEX_HOME/sessions`, defaulting to `~/.codex/sessions`. It checks up to 12 recently modified JSONL files and reads up to the last 2 MiB of each for `event_msg` records with `token_count` and Codex rate limits. Remote-only sessions, missing limits, long records and format changes can leave Pulse without data. After switching accounts it can show the previous account's snapshot until a new one arrives. Check your Codex client before relying on a reading.

**No data?** Run another local Codex turn and refresh. Check that both apps use the same Codex home. Apps launched from Finder may not inherit shell environment variables. Never paste raw sessions, credentials or private paths into an issue. See [SECURITY.md](SECURITY.md).

## Build from source

Clone this repository and run commands from its root.

**Windows** requires .NET 10 SDK and Inno Setup 6 for packaging.

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:DebugType=None -o publish
Start-Process .\publish\CodexPulse.exe -ArgumentList '--check' -Wait -PassThru
& 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe' packaging\windows.iss
```

**macOS** requires Xcode with Swift 5 language mode and the macOS SDK.

```sh
bash mac/build.sh
```

Packages land in `out/`. The Windows workflow tests a silent installation, the installed parser and rendering checks, and uninstall. The Mac workflow checks both CPU slices, runs the parser and panel tests, verifies the disk image and runs the packaged checks from a read-only mount. Version tags trigger [release automation](.github/workflows/release.yml).

## Contributing

Small focused pull requests are welcome. Include your OS, expected behavior and a test using synthetic data. For interface changes, include a screenshot with sample values. Keep local session access limited and explain any new permissions.

## Credits and license

Inspired by [Afnan's Claude Usage Widget](https://github.com/smafnan/claude-usage-widget). Built independently with WPF and SwiftUI. This community project is unaffiliated with OpenAI.

[MIT License](LICENSE) © 2026 Afnan.
