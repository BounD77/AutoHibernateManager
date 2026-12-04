# AutoHibernate Manager

Windows Forms utility for deciding when a Windows PC may hibernate. The monitor and UI are independent; every blocking reason is exposed, and missing required monitoring data fails closed.

## Requirements

- Windows 10 or later
- .NET 10 SDK
- VS Code with the C# Dev Kit extension

## Build and test

```powershell
dotnet build AutoHibernateManager.slnx -c Release
dotnet test AutoHibernateManager.slnx -c Release
```

These commands build and test decision logic only. The application must never be tested by triggering a sleep or hibernation transition on a developer machine.

## Design constraints

- Low idle overhead; no GPU workloads, animation, tight polling loops, or frequent log writes.
- User idle is based on `GetLastInputInfo`.
- Media playback uses Windows Media Session events.
- Process exclusions are configurable.
- Disk blocking uses both active time and read/write throughput, with sustained threshold evaluation.
- The decision is rechecked immediately before any future transition request.
- If a required data source fails, hibernation stays blocked and the reason is visible.

## Status

The current implementation monitors user idle, excluded processes, Windows media sessions, CPU and GPU load, and disk active time plus read/write throughput. Sustained GPU activity above the configured threshold blocks hibernation. It exposes the eligibility decision in the WinForms shell and system tray, loads validated settings from the user's local app data, rechecks a fresh monitoring snapshot immediately before requesting a transition, and fails closed when a required provider is unavailable.

The Windows transition adapter is behind an injectable interface. Automated builds and tests do not invoke it. This repository's local validation has not launched the application or attempted a sleep/hibernation transition.

The app starts in the notification area. Use **Open** or **Settings** from the tray menu to show the settings window. The tray menu's first row reports the current state, and the shield-and-moon icon changes accent color with that state. `--monitor-only` keeps monitoring active while disabling all power transitions; `--show-settings` opens the settings window for diagnostics.

The app allows only one instance per Windows session. After a system resume, it refreshes user-idle data and measures idle time from the resume event so time spent hibernating does not count toward the next hibernation interval.
