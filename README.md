# OMEN 45L Lights

Small Windows app that drives **OMEN 45L case lighting** without OMEN Gaming Hub.

It talks directly to the case lighting board over HID (`VID_103C` / `PID_84FD`). Per-zone on/off, brightness, and RGB. Optional apply-at-sign-in.

Not affiliated with HP.

## What it controls

| Zone | Notes |
|------|--------|
| Front fans | All three front fans together |
| Front logo | Case emblem |
| Interior light bar | Inside the glass |
| CPU / cooler | Lighting-board cooler zone |

Each zone has its own brightness and red/green/blue sliders. Fan LEDs often look yellow-green at 255/255/255 — drop **Green** (and a bit of **Red**) for a cleaner white.

## What it does **not** control

- **Kingston Fury RAM RGB** (those DIMMs use a different path; Hub/WMI, not this board)
- GPU lighting
- Other OMEN models (laptops, 25L/30L/35L, etc.) unless they use the same `103C:84FD` board
- The case LCD panel

## Requirements

- HP **OMEN 45L** (Articuno / GT22-class) with the stock lighting board
- Windows 10/11, 64-bit
- .NET Framework 4.x (already on Windows)

You do **not** need Gaming Hub. If Hub is installed, it may fight this app and put fans back on rainbow.

## Run

1. Download `OmenLights.exe` from [Releases](../../releases), or build (below).
2. Double-click it. Check the zones you want on, set color/brightness, **Apply**.
3. Optional: **Apply these settings when I sign in** (creates a logon scheduled task).

Settings are stored next to the exe as `settings.txt`.

Factory rainbow still shows for a few seconds at power-on, until Windows logs in and the task runs.

## Build

From PowerShell in this folder:

```powershell
.\build.ps1
```

Or:

```text
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /platform:x64 /optimize /out:OmenLights.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll OmenLights.cs
```

## Uninstall

- Delete `OmenLights.exe` and `settings.txt`.
- Remove the logon task: Task Scheduler → **OmenFansOffAtLogon**, or:

```powershell
Unregister-ScheduledTask -TaskName 'OmenFansOffAtLogon' -Confirm:$false
```

Lights go back to the board’s default (usually rainbow) after a power cycle if nothing else is driving them.

## Protocol

HID output report, 59 bytes (report ID `0` + 58-byte payload). Payload starts `3A 12`. Command `01` = static color, `05` = off. Zone byte: logo `01`, interior bar `02`, CPU `04`, bottom/mid/top front fans `05`/`06`/`07`.

HID layout is based on community writeups of the 45L lighting board (notably [iPentec](https://www.ipentec.com/document/hardware/hardware-hp-omen-45l-turn-off-led-light-before-signing-in-to-windows)), then checked on a GT22-class 45L.

## Disclaimer

Unofficial. Use at your own risk. Sending the wrong HID traffic could confuse the lighting board until you power-cycle. This is not an HP product.
