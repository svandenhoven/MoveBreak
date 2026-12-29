---
title: MoveBreak
description: A Windows tray app with animated seated, standing and floor exercise breaks.
---

A small Windows tray app (C# / WPF, .NET 11) that reminds you to move.
Every hour (configurable) a reminder card pops up with a 1–5 minute routine. An animated coach
shows each move, and a countdown ring moves you to the next one automatically.

[Download the latest Windows x64 installer](https://github.com/svandenhoven/MoveBreak/releases/latest)
from the release's **Assets** section.

## Features

- Runs in the background with a system-tray icon. Double-click the icon to take a break now.
- Starts automatically when you sign in to Windows. You can turn this off in Settings.
- Interval from 15 to 180 minutes, plus a snooze length.
- Set the break duration from 1 to 5 minutes and the exercise count from 1 to 4 in Settings.
  Defaults are 3 minutes and 4 exercises. Each move gets an equal share of the time.
- Open **Settings > Exercise catalog** to browse the moves. Choose one or more exercise types.
  MoveBreak rotates through the included routines, keeping each break to one type.
  For shorter sets, the starting move changes each time the routine returns.
  - Desktop lets you stay seated for reaches, marching, side bends and heel lifts.
  - Standing is the default. Stand behind your desk for moves such as marching, curls and calf raises.
  - Training needs floor space for sit-ups, glute bridges, forearm planks and push-ups.
- Select **Try a break now** to try your choices before saving them.
- Pause, skip or go to the next move. Pause reminders for 30 min, 1 hour, 2 hours or until you resume.
- Optional work-hours-only mode (for example 08:00–18:00, not on weekends).
- Locking your PC for 5+ minutes counts as a break. The timer also resets after sleep.
- Counts your completed breaks for today and in total.

## Build and run

Requires Windows 10/11 and the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```powershell
cd MoveBreak
dotnet run
```

## Go Task shortcuts

With [Go Task](https://taskfile.dev/) installed, run `task` from the project folder
to list the available commands. Exit MoveBreak from the tray before rebuilding or
cleaning a copy that is running.

- `task restore` restores .NET dependencies.
- `task build` and `task release` build the Debug and Release versions.
- `task run` runs the Debug app with the terminal attached.
- `task start` starts the Release app in the background so you can close the terminal.
- `task installer` packages the current version without changing it or launching setup.
- `task clean` cleans the regular Debug and Release builds and keeps the installer.

## Versioning and releases

Run `task version` to see the current version from `MoveBreak.csproj`. For a patch
release, commit and push your changes to `main`, then run `task publish` on a clean
working tree. Starting from 1.0.0, this builds
`installer\MoveBreak-Setup-1.0.1.exe` and saves 1.0.1 only after the installer passes
the version check. It commits the version change and pushes `main` and `v1.0.1` together.
The [Release workflow](https://github.com/svandenhoven/MoveBreak/actions/workflows/release.yml)
then builds from the tag and attaches the verified installer to a GitHub Release.
Check the workflow for completion. If the workflow fails, rerun it instead of bumping again.

To choose the version separately, run one of these commands, then `task installer`:

- `task version:patch` changes 1.2.3 to 1.2.4.
- `task version:minor` changes 1.2.3 to 1.3.0.
- `task version:major` changes 1.2.3 to 2.0.0.

After a manual bump, commit and push the version change, then use `task publish:current`
to release that exact version without another increment. Use `task installer` for a local build only.
Settings shows the running version. When updating, setup shows the installed and incoming versions.

## Build a Windows installer

Run `task installer` or use the .NET SDK directly from the project folder:

```powershell
dotnet publish .\MoveBreak.csproj -c Release -p:BuildSetup=true
```

Copy the versioned executable from `installer` to the other Windows x64 PC and run it.
The unversioned `installer\MoveBreak-Setup.exe` is a copy of the latest build.
The package includes the .NET runtime. Setup installs a copy of itself as
`%LOCALAPPDATA%\Programs\MoveBreak\MoveBreak.exe` for the current user, without elevation.
The installed copy runs as the tray app. The first launch extracts WPF runtime files
to the .NET bundle cache. This is intentional even if publishing reports NETSDK1244.

Setup offers Start menu and desktop shortcuts, launch after installation and automatic
startup at Windows sign-in. Sign-in startup defaults to on for new users. You can change
it in Settings. The installer is unsigned. On a managed PC, check your organisation's
software policy before running or distributing it.

To update, save any open settings, run the new installer and choose **Update**.
Setup asks the installed app to exit and relaunches it unless you clear the launch option.
If an older version cannot close automatically, exit it from the tray and run setup again.
Cancelling before you select **Update** leaves the app running.

To remove it, exit
MoveBreak and select **Settings > Apps > Installed apps > MoveBreak > Uninstall** in Windows.
Updates and removal keep your settings and break history in `%AppData%\MoveBreak\settings.json`.

## Customise

- Add or change moves in `Exercises.cs`. Each move is a list of key-frame `Pose`s (arm angles,
  foot positions, torso lean, head tilt). The figure blends between them, and knees are solved automatically.
- Define routines at the bottom of the same file. Each uses one exercise type and has its own
  accent colour. The catalog lists the distinct moves from these routines.
