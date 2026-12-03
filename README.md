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

This repository currently contains the application shell and decision model. Native monitoring providers and the transition adapter are not implemented yet.
