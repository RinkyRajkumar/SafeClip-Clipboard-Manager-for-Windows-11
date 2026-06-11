# SafeClip

SafeClip is a local-first clipboard manager for Windows 11. It monitors supported
clipboard formats through `AddClipboardFormatListener`, stores history in SQLite,
flags risky shell content, refuses to persist likely secrets, removes URL tracking
parameters, and provides a searchable WPF interface plus a global quick-paste
overlay.

## Features

- WPF MVVM desktop UI with history, pinned, risky, URL, and settings views
- SQLite storage at `%APPDATA%\SafeClip\safeclip.db`
- Clipboard monitoring for Unicode/plain text, HTML, and file-drop lists
- SHA-256 duplicate detection with event debounce and self-write suppression
- Local risk scanning for destructive, encoded, downloaded, or obfuscated commands
- Sensitive-data protection for passwords, OTPs, tokens, private keys, JWTs, and
  checksum-valid payment card numbers
- URL tracking cleanup with original and cleaned previews
- System tray controls and configurable global hotkey (`Ctrl+Shift+V` by default)
- Pinned item retention, count limits, age-based cleanup, search, and risk filters
- Dark, light, and Windows-system theme modes
- No telemetry, cloud backend, external AI API, or network upload code

## Requirements

- Windows 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Visual Studio 2022 with the **.NET desktop development** workload, or the .NET CLI

## Build and run

```powershell
dotnet restore .\SafeClip.sln
dotnet build .\SafeClip.sln -c Release
dotnet run --project .\src\SafeClip.App\SafeClip.App.csproj
```

Run tests:

```powershell
dotnet test .\SafeClip.sln -c Release
```

Create a self-contained Windows x64 folder:

```powershell
dotnet publish .\src\SafeClip.App\SafeClip.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true
```

## Project layout

```text
SafeClip.sln
src/SafeClip.App/
  Data/             SQLite repository and schema initialization
  Infrastructure/   MVVM primitives and application paths
  Interop/          Win32 clipboard and hotkey declarations
  Models/           Clipboard, risk, URL, and settings models
  Services/         Monitoring, scanners, URL cleanup, tray, theme, settings
  ViewModels/       Main application view model
  Views/            Quick overlay and risk warning dialog
tests/SafeClip.Tests/
  Scanner, detector, URL, hash, and real SQLite repository tests
```

## Privacy model

SafeClip does not contain telemetry, cloud synchronization, analytics, advertising,
or external AI integrations. Clipboard history is written only to the current
Windows user's roaming AppData folder. Likely secrets are discarded before the
repository is called, and notifications identify only the detected category, never
the clipboard value.

Clipboard data is inherently accessible to desktop applications running in the
same interactive Windows session. SafeClip reduces persistence and network risk;
it cannot prevent another local process from reading the clipboard directly.
Protect the Windows account, keep the OS updated, and avoid copying secrets when
untrusted desktop software is running.

## Storage and recovery

The database contains `clips`, `settings`, and `ignored_patterns` tables and uses
WAL mode. On schema/open failure, SafeClip moves the damaged database to a
timestamped `.corrupt-*` backup beside the original and initializes a new database.
Pinned clips are excluded from automatic count and age cleanup.

## Screenshots

Screenshots are intentionally left as placeholders until release branding and an
application icon are finalized.

- Main history window: `docs/screenshots/main-window.png`
- Quick-paste overlay: `docs/screenshots/quick-overlay.png`
- Risk warning dialog: `docs/screenshots/risk-warning.png`

## Roadmap

- Add optional encrypted-at-rest history using Windows DPAPI
- Add image clipboard capture with bounded local image storage
- Add per-application exclusions and richer source-window metadata
- Add signed MSIX packaging, update delivery, and Windows notification toasts
- Add keyboard shortcut editing with arbitrary key combinations
- Add import/export for non-sensitive pinned clips
